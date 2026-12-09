using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace VMCompiler;

internal sealed class Label
{
    public string Name { get; }
    internal int? Position { get; set; }
    internal Label( string name ) => Name = name;
}

internal sealed class DeferredHeapSize { }

internal sealed class VmProgram
{
    private readonly List<object[]> _instructions = new();
    private readonly List<Label> _labels = new();
    private int _words;
    public int WordCount => _words;
    public Label NewLabel( string name ) { var label = new Label( $"{name}_{_labels.Count}" ); _labels.Add( label ); return label; }
    public void Mark( Label label )
    {
        if ( label.Position is not null ) throw new InvalidOperationException( $"Duplicate label {label.Name}" );
        label.Position = _words;
    }
    public void Emit( string mnemonic, params object[] args )
    {
        var words = new object[args.Length + 1];
        words[0] = mnemonic;
        args.CopyTo( words, 1 );
        _instructions.Add( words );
        _words += words.Length;
    }
    public void Jump( string condition, Label target ) => Emit( condition, "NOREG", target );
    public void Move( string destination, string from ) => Emit( "MOV", destination, from );
    public void LoadImmediate( string destination, long value ) => Emit( "MOV", destination, "NOREG", value );
    public string ToAssembly( int heapBytes )
    {
        var builder = new StringBuilder();
        foreach ( object[] line in _instructions )
        {
            var parts = line.Select( x => x switch
            {
                DeferredHeapSize => heapBytes.ToString( CultureInfo.InvariantCulture ),
                Label l => ( l.Position ?? throw new InvalidOperationException( $"Unbound label {l.Name}" ) ).ToString( CultureInfo.InvariantCulture ),
                string s when s.StartsWith( '\u0001' ) => Quote( s[1..] ),
                string s => s.ToLowerInvariant(),
                long n => n.ToString( CultureInfo.InvariantCulture ),
                int n => n.ToString( CultureInfo.InvariantCulture ),
                _ => throw new InvalidOperationException( "Unknown assembler operand" )
            } );
            builder.AppendLine( string.Join( " ", parts ) );
        }
        return builder.ToString();
    }
    public static string StringOperand( string value ) => "\u0001" + value;
    internal static string Quote( string s )
        => "\"" + s.Replace( "\\", "\\\\" ).Replace( "\"", "\\\"" ).Replace( "\n", "\\n" ).Replace( "\r", "\\r" ).Replace( "\t", "\\t" ).Replace( "\0", "\\0" ) + "\"";
}

/// <summary>Encodes the existing VM's instruction words without changing the native ISA.</summary>
public static class VmAssembler
{
    public static readonly IReadOnlyDictionary<string, long> Mnemonics = BuildMap();
    private static Dictionary<string, long> BuildMap()
    {
        string[] regs = ["gra", "grb", "grc", "grd", "gre", "grf", "acc", "rr", "sp", "bp", "ic"];
        var map = new Dictionary<string, long>( StringComparer.OrdinalIgnoreCase );
        for ( int i = 0; i < regs.Length - 1; i++ ) map[regs[i]] = -0x7E5120 - i;
        map["ic"] = -0x7E5130;
        var codes = new (string Mnemonic, long Value)[]
        {
            ("push",-0x7E5131), ("pop",-0x7E5132), ("mov",-0x7E5133), ("movb",-0x7E5134),
            ("movw",-0x7E5135), ("movd",-0x7E5136), ("movf",-0x8E5137), ("cmp",-0x7E5138),
            ("ret",-0x7E5139), ("add",-0x7E5140), ("sub",-0x7E5141), ("mul",-0x7E5142),
            ("div",-0x7E5143), ("mod",-0x7E5144), ("inc",-0x7E5145), ("dec",-0x7E5146),
            ("greater",-0x7E5147), ("less",-0x7E5148), ("and",-0x7E5149), ("or",-0x7E5150),
            ("xor",-0x7E5151), ("not",-0x7E5152), ("lshift",-0x7E5153), ("rshift",-0x7E5154),
            ("jmp",-0x7E5155), ("tjmp",-0x7E5156), ("fjmp",-0x7E5157), ("getc",-0x7E5160),
            ("strout",-0x7E5161), ("numout",-0x7E5162), ("hexout",-0x7E5163),
            ("deref",-0x7E5164), ("entry",-0x7E5165), ("noreg",-0x7E5166), ("stall",-0x7E5167),
            ("alloc",-0x7E5170), ("dealloc",-0x7E5171), ("accm",-0x7E5172)
        };
        foreach ( var (key, value) in codes ) map.Add( key, value );
        map.Add( "*", -0x7E5164 );
        return map;
    }

    public sealed class Image : IDisposable
    {
        private readonly List<nint> _strings = new();
        public long[] Words { get; }
        internal Image( long[] words, List<nint> strings ) { Words = words; _strings = strings; }
        public void Dispose()
        {
            foreach ( nint ptr in _strings ) Marshal.FreeHGlobal( ptr );
            _strings.Clear();
        }
    }

    public static Image Assemble( string text )
    {
        var words = new List<long>();
        var allocations = new List<nint>();
        try
        {
            foreach ( var token in ParseAssemblyWords( text ) )
            {
                if ( token.Quoted )
                {
                    nint ptr = Marshal.StringToHGlobalAnsi( token.Text );
                    allocations.Add( ptr );
                    words.Add( ptr.ToInt64() );
                }
                else if ( Mnemonics.TryGetValue( token.Text, out long opcode ) ) words.Add( opcode );
                else if ( long.TryParse( token.Text, System.Globalization.NumberStyles.Integer,
                          System.Globalization.CultureInfo.InvariantCulture, out long n ) ) words.Add( n );
                else throw new FormatException( $"Unknown assembly token '{token.Text}'" );
            }
            return new Image( words.ToArray(), allocations );
        }
        catch
        {
            foreach ( nint ptr in allocations ) Marshal.FreeHGlobal( ptr );
            throw;
        }
    }
    private static IEnumerable<(string Text, bool Quoted)> ParseAssemblyWords( string source )
    {
        int i = 0;
        while ( i < source.Length )
        {
            if ( char.IsWhiteSpace( source[i] ) ) { i++; continue; }
            if ( source[i] != '"' )
            {
                int start = i;
                while ( i < source.Length && !char.IsWhiteSpace( source[i] ) ) i++;
                yield return (source[start..i], false);
                continue;
            }
            i++;
            var value = new StringBuilder();
            bool terminated = false;
            while ( i < source.Length )
            {
                char c = source[i++];
                if ( c == '"' ) { terminated = true; break; }
                if ( c == '\\' )
                {
                    if ( i >= source.Length ) throw new FormatException( "Unterminated assembly string escape" );
                    c = source[i++] switch
                    {
                        'n' => '\n',
                        'r' => '\r',
                        't' => '\t',
                        '0' => '\0',
                        '\\' => '\\',
                        '"' => '"',
                        _ => throw new FormatException( "Invalid assembly string escape" )
                    };
                }
                value.Append( c );
            }
            if ( !terminated ) throw new FormatException( "Unterminated assembly string" );
            yield return (value.ToString(), true);
        }
    }

}
