using VMCompiler;

if ( args.Length == 0 || args.Contains( "--help" ) || args.Contains( "-h" ) )
{
    Console.WriteLine( "VMCompiler (no VM modifications required)\nUsage: vmc <input.vmc> [-o output.asm] [--run] [--legacy-run] [--dll path/to/vm-lib.dll]\n--run requires an existing Windows x64 vm-lib.dll with execute_checked.\n--legacy-run explicitly permits the older unbounded native execute export." );
    return args.Length == 0 ? 1 : 0;
}
try
{
    string input = args[0];
    string output = Path.ChangeExtension( input, ".asm" );
    string dll = "vm-lib.dll";
    bool run = false, legacy = false;
    for ( int i = 1; i < args.Length; i++ )
    {
        switch ( args[i] )
        {
            case "-o":
                if ( ++i >= args.Length ) throw new ArgumentException( "-o requires a file path" );
                output = args[i]; break;
            case "--dll":
                if ( ++i >= args.Length ) throw new ArgumentException( "--dll requires a file path" );
                dll = args[i]; break;
            case "--run": run = true; break;
            case "--legacy-run": legacy = true; run = true; break;
            default: throw new ArgumentException( $"Unknown option '{args[i]}'" );
        }
    }
    CompileResult program = Compiler.Compile( File.ReadAllText( input ) );
    File.WriteAllText( output, program.Assembly );
    Console.Error.WriteLine( $"Wrote {output} ({program.InstructionWords} instruction words, {program.HeapBytes} bytes of local storage)" );
    if ( run )
    {
        var r = NativeVmRunner.Run( program.Assembly, dll, legacy );
        Console.Error.WriteLine( $"\nVM returned: RR={r.RR} ACC={r.ACC} IC={r.IC} Flag={r.BooleanFlag}" );
    }
    return 0;
}
catch ( Exception ex ) when ( ex is CompilationException or ArgumentException or IOException or FormatException or InvalidOperationException or NotSupportedException or DllNotFoundException or EntryPointNotFoundException or PlatformNotSupportedException or BadImageFormatException )
{
    Console.Error.WriteLine( $"error: {ex.Message}" );
    return 1;
}
