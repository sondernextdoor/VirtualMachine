namespace VMCompiler;

public readonly record struct SourceLocation( int Line, int Column )
{
    public override string ToString() => $"{Line}:{Column}";
}

public sealed class CompilationException : Exception
{
    public SourceLocation Location { get; }
    public CompilationException( SourceLocation location, string message )
        : base( $"{location}: {message}" ) => Location = location;
}

internal enum TokenKind { Identifier, Number, String, Symbol, End }
internal readonly record struct Token( TokenKind Kind, string Value, SourceLocation Location )
{
    public bool Is( string text ) => Value == text;
}

internal sealed class Lexer
{
    private readonly string _source;
    private readonly List<Token> _tokens = new();
    private int _index, _line = 1, _column = 1;
    private static readonly string[] Doubles =
        ["==", "!=", "<=", ">=", "&&", "||", "<<", ">>", "+=", "-=", "*=", "/=", "%=", "++", "--"];

    public Lexer( string source ) => _source = source;
    private char Peek( int offset = 0 ) => _index + offset < _source.Length ? _source[_index + offset] : '\0';
    private char Next()
    {
        char c = Peek();
        if ( _index < _source.Length ) _index++;
        if ( c == '\n' ) { _line++; _column = 1; } else _column++;
        return c;
    }

    public List<Token> Lex()
    {
        while ( Peek() != '\0' )
        {
            if ( char.IsWhiteSpace( Peek() ) ) { Next(); continue; }
            if ( Peek() == '/' && ( Peek( 1 ) == '/' || ( Peek( 1 ) == '*' && Peek( 2 ) == '/' ) ) )
            {
                // The language's original //* line comment, plus conventional // comments.
                while ( Peek() != '\0' && Peek() != '\n' ) Next();
                continue;
            }
            if ( Peek() == '/' && Peek( 1 ) == '*' )
            {
                var start = new SourceLocation( _line, _column );
                Next(); Next();
                while ( Peek() != '\0' && !( Peek() == '*' && Peek( 1 ) == '/' ) ) Next();
                if ( Peek() == '\0' ) throw new CompilationException( start, "Unterminated block comment" );
                Next(); Next();
                continue;
            }
            var at = new SourceLocation( _line, _column );
            if ( char.IsLetter( Peek() ) || Peek() == '_' )
            {
                var str = "";
                while ( char.IsLetterOrDigit( Peek() ) || Peek() == '_' ) str += Next();
                _tokens.Add( new( TokenKind.Identifier, str, at ) );
                continue;
            }
            if ( char.IsDigit( Peek() ) )
            {
                var str = "";
                while ( char.IsDigit( Peek() ) ) str += Next();
                _tokens.Add( new( TokenKind.Number, str, at ) );
                continue;
            }
            if ( Peek() == '"' )
            {
                Next();
                var str = "";
                while ( Peek() != '"' && Peek() != '\0' )
                {
                    if ( Peek() == '\\' )
                    {
                        Next();
                        str += Next() switch
                        {
                            'n' => '\n',
                            'r' => '\r',
                            't' => '\t',
                            '\\' => '\\',
                            '"' => '"',
                            '0' => '\0',
                            _ => throw new CompilationException( at, "Invalid string escape" )
                        };
                    }
                    else str += Next();
                }
                if ( Peek() != '"' ) throw new CompilationException( at, "Unterminated string" );
                Next();
                _tokens.Add( new( TokenKind.String, str, at ) );
                continue;
            }
            string two = "" + Peek() + Peek( 1 );
            if ( Doubles.Contains( two ) )
            {
                Next(); Next();
                _tokens.Add( new( TokenKind.Symbol, two, at ) );
                continue;
            }
            if ( "+-*/%=!<>&|^~;:,(){}".Contains( Peek() ) )
            {
                _tokens.Add( new( TokenKind.Symbol, Next().ToString(), at ) );
                continue;
            }
            throw new CompilationException( at, $"Unexpected character '{Peek()}'" );
        }
        _tokens.Add( new( TokenKind.End, "<eof>", new SourceLocation( _line, _column ) ) );
        return _tokens;
    }
}

internal enum ValueType { Void, Byte, Word, Dword, Qword, String, Bool, Determine }

internal static class Types
{
    public static ValueType Parse( Token token ) => token.Value switch
    {
        "void" => ValueType.Void,
        "byte" => ValueType.Byte,
        "word" => ValueType.Word,
        "dword" => ValueType.Dword,
        "qword" => ValueType.Qword,
        "string" => ValueType.String,
        "bool" => ValueType.Bool,
        "determine" => ValueType.Determine,
        _ => throw new CompilationException( token.Location, $"Unknown type '{token.Value}'" )
    };
    public static bool IsNumeric( ValueType type ) => type is ValueType.Byte or ValueType.Word or ValueType.Dword or ValueType.Qword;
    public static void RequireAssignable( ValueType target, ValueType source, SourceLocation location )
    {
        if ( target == source || ( IsNumeric( target ) && IsNumeric( source ) ) ) return;
        throw new CompilationException( location, $"Cannot assign {source} to {target}" );
    }
}

internal abstract record Expression( SourceLocation Location );
internal sealed record NumberExpr( long Number, SourceLocation At ) : Expression( At );
internal sealed record StringExpr( string Text, SourceLocation At ) : Expression( At );
internal sealed record BoolExpr( bool Value, SourceLocation At ) : Expression( At );
internal sealed record NameExpr( string Name, SourceLocation At ) : Expression( At );
internal sealed record UnaryExpr( string Op, Expression Value, SourceLocation At ) : Expression( At );
internal sealed record BinaryExpr( string Op, Expression Left, Expression Right, SourceLocation At ) : Expression( At );
internal sealed record CallExpr( string Name, IReadOnlyList<Expression> Args, SourceLocation At ) : Expression( At );

internal abstract record Statement( SourceLocation Location );
internal sealed record BlockStmt( IReadOnlyList<Statement> Statements, SourceLocation At ) : Statement( At );
internal sealed record VariableStmt( ValueType Type, string Name, Expression? Initializer, SourceLocation At ) : Statement( At );
internal sealed record AssignStmt( string Name, string Op, Expression? Value, SourceLocation At ) : Statement( At );
internal sealed record ExpressionStmt( Expression Value, SourceLocation At ) : Statement( At );
internal sealed record IfStmt( Expression Condition, Statement True, Statement? False, SourceLocation At ) : Statement( At );
internal sealed record WhileStmt( Expression Condition, Statement Body, SourceLocation At ) : Statement( At );
internal sealed record ForStmt( Statement? Initialize, Expression? Condition, Statement? Increment, Statement Body, SourceLocation At ) : Statement( At );
internal sealed record ReturnStmt( Expression? Value, SourceLocation At ) : Statement( At );
internal sealed record BreakStmt( SourceLocation At ) : Statement( At );
internal sealed record ContinueStmt( SourceLocation At ) : Statement( At );
internal sealed record FunctionStmt( string Name, IReadOnlyList<(ValueType Type, string Name, SourceLocation Location)> Params, ValueType ReturnType, BlockStmt Body, SourceLocation At ) : Statement( At );
