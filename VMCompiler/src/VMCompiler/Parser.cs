namespace VMCompiler;

internal sealed class Parser
{
    private readonly IReadOnlyList<Token> _tokens;
    private int _index;
    private Token Current => _tokens[_index];
    private Token Look( int ahead = 1 ) => _tokens[Math.Min( _index + ahead, _tokens.Count - 1 )];
    private Token Next() { var result = Current; if ( _index < _tokens.Count - 1 ) _index++; return result; }
    private bool Match( string text ) { if ( !Current.Is( text ) ) return false; Next(); return true; }
    private Token Expect( string text )
    {
        if ( !Current.Is( text ) ) throw new CompilationException( Current.Location, $"Expected '{text}', got '{Current.Value}'" );
        return Next();
    }
    private Token Identifier()
    {
        if ( Current.Kind != TokenKind.Identifier ) throw new CompilationException( Current.Location, "Expected identifier" );
        return Next();
    }

    public Parser( IReadOnlyList<Token> tokens ) => _tokens = tokens;
    private static bool IsType( string value ) => value is "byte" or "word" or "dword" or "qword" or "bool" or "string" or "determine";

    public BlockStmt ParseProgram()
    {
        var items = new List<Statement>();
        while ( Current.Kind != TokenKind.End ) items.Add( ParseStatement() );
        return new BlockStmt( items, new SourceLocation( 1, 1 ) );
    }

    private Statement ParseStatement()
    {
        Token start = Current;
        if ( Match( "{" ) ) return ParseBlock( start.Location );
        if ( Current.Is( "function" ) ) return ParseFunction();
        if ( Current.Is( "if" ) )
        {
            Next(); Expect( "(" ); var condition = ParseExpression(); Expect( ")" );
            var yes = ParseStatement();
            var no = Match( "else" ) ? ParseStatement() : null;
            return new IfStmt( condition, yes, no, start.Location );
        }
        if ( Current.Is( "while" ) )
        {
            Next(); Expect( "(" ); var condition = ParseExpression(); Expect( ")" );
            return new WhileStmt( condition, ParseStatement(), start.Location );
        }
        if ( Current.Is( "for" ) )
        {
            Next(); Expect( "(" );
            Statement? init = null;
            if ( !Current.Is( ";" ) ) init = ParseSimpleStatement( requireSemicolon: false );
            Expect( ";" );
            Expression? condition = null;
            if ( !Current.Is( ";" ) ) condition = ParseExpression();
            Expect( ";" );
            Statement? increment = null;
            if ( !Current.Is( ")" ) ) increment = ParseSimpleStatement( requireSemicolon: false );
            Expect( ")" );
            return new ForStmt( init, condition, increment, ParseStatement(), start.Location );
        }
        if ( Match( "return" ) )
        {
            Expression? value = Current.Is( ";" ) ? null : ParseExpression();
            Expect( ";" ); return new ReturnStmt( value, start.Location );
        }
        if ( Match( "break" ) ) { Expect( ";" ); return new BreakStmt( start.Location ); }
        if ( Match( "continue" ) ) { Expect( ";" ); return new ContinueStmt( start.Location ); }
        return ParseSimpleStatement( requireSemicolon: true );
    }

    private BlockStmt ParseBlock( SourceLocation start )
    {
        var statements = new List<Statement>();
        while ( !Current.Is( "}" ) )
        {
            if ( Current.Kind == TokenKind.End ) throw new CompilationException( start, "Unclosed block" );
            statements.Add( ParseStatement() );
        }
        Expect( "}" ); return new BlockStmt( statements, start );
    }

    private FunctionStmt ParseFunction()
    {
        Token start = Expect( "function" );
        string name = Identifier().Value;
        Expect( "(" );
        var parameters = new List<(ValueType Type, string Name, SourceLocation Location)>();
        if ( !Current.Is( ")" ) )
        {
            do
            {
                Token typeToken = Identifier();
                var type = Types.Parse( typeToken );
                if ( type is ValueType.Void or ValueType.Determine )
                    throw new CompilationException( typeToken.Location, "Function parameters require concrete types" );
                var param = Identifier();
                if ( parameters.Any( x => x.Name == param.Value ) )
                    throw new CompilationException( param.Location, $"Duplicate parameter '{param.Value}'" );
                parameters.Add( (type, param.Value, param.Location) );
            } while ( Match( "," ) );
        }
        Expect( ")" );
        Expect( "returns" );
        ValueType returnType = Types.Parse( Identifier() );
        if ( returnType == ValueType.Determine ) throw new CompilationException( start.Location, "Function return type cannot be determine" );
        var open = Expect( "{" );
        return new FunctionStmt( name, parameters, returnType, ParseBlock( open.Location ), start.Location );
    }

    private Statement ParseSimpleStatement( bool requireSemicolon )
    {
        Token start = Current;
        Statement statement;
        if ( IsType( Current.Value ) )
        {
            var type = Types.Parse( Next() );
            var name = Identifier();
            Expression? value = Match( "=" ) ? ParseExpression() : null;
            statement = new VariableStmt( type, name.Value, value, start.Location );
        }
        else if ( Current.Kind == TokenKind.Identifier &&
                 ( Look().Value is "=" or "+=" or "-=" or "*=" or "/=" or "%=" or "++" or "--" ) )
        {
            string name = Next().Value;
            string op = Next().Value;
            Expression? rhs = op is "++" or "--" ? null : ParseExpression();
            statement = new AssignStmt( name, op, rhs, start.Location );
        }
        else statement = new ExpressionStmt( ParseExpression(), start.Location );
        if ( requireSemicolon ) Expect( ";" );
        return statement;
    }

    private static int Precedence( string op ) => op switch
    {
        "||" => 1,
        "&&" => 2,
        "|" => 3,
        "^" => 4,
        "&" => 5,
        "==" or "!=" => 6,
        "<" or ">" or "<=" or ">=" => 7,
        "<<" or ">>" => 8,
        "+" or "-" => 9,
        "*" or "/" or "%" => 10,
        _ => 0
    };

    private Expression ParseExpression( int minimum = 1 )
    {
        var left = ParsePrefix();
        while ( true )
        {
            var op = Current;
            int priority = Precedence( op.Value );
            if ( priority < minimum ) break;
            Next();
            left = new BinaryExpr( op.Value, left, ParseExpression( priority + 1 ), op.Location );
        }
        return left;
    }

    private Expression ParsePrefix()
    {
        var token = Next();
        if ( token.Value is "!" or "~" or "-" or "+" )
            return new UnaryExpr( token.Value, ParseExpression( 11 ), token.Location );
        if ( token.Is( "(" ) )
        {
            var value = ParseExpression(); Expect( ")" ); return value;
        }
        if ( token.Kind == TokenKind.Number )
        {
            if ( !long.TryParse( token.Value, out long n ) ) throw new CompilationException( token.Location, "Integer is outside signed 64-bit range" );
            return new NumberExpr( n, token.Location );
        }
        if ( token.Kind == TokenKind.String ) return new StringExpr( token.Value, token.Location );
        if ( token.Is( "true" ) || token.Is( "false" ) ) return new BoolExpr( token.Is( "true" ), token.Location );
        if ( token.Kind == TokenKind.Identifier )
        {
            if ( !Match( "(" ) ) return new NameExpr( token.Value, token.Location );
            var arguments = new List<Expression>();
            if ( !Current.Is( ")" ) )
            {
                do { arguments.Add( ParseExpression() ); } while ( Match( "," ) );
            }
            Expect( ")" );
            return new CallExpr( token.Value, arguments, token.Location );
        }
        throw new CompilationException( token.Location, $"Expected expression, got '{token.Value}'" );
    }
}
