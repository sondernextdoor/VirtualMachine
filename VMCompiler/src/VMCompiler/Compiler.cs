namespace VMCompiler;

public sealed record CompileResult( string Assembly, int InstructionWords, int HeapBytes );

/// <summary>Compiles the original VMC language to the existing VM's assembly dialect.</summary>
public static class Compiler
{
    public static CompileResult Compile( string source )
    {
        var ast = new Parser( new Lexer( source ).Lex() ).ParseProgram();
        return new CodeGenerator( ast ).Generate();
    }
}

internal sealed record Slot( ValueType Type, int Index );
internal sealed class Scope
{
    private readonly Dictionary<string, Slot> _symbols = new( StringComparer.Ordinal );
    private readonly Scope? _parent;
    public Scope( Scope? parent = null ) => _parent = parent;
    public void Declare( string name, Slot slot, SourceLocation at )
    {
        if ( !_symbols.TryAdd( name, slot ) ) throw new CompilationException( at, $"Duplicate variable '{name}' in scope" );
    }
    public Slot Find( string name, SourceLocation at )
    {
        if ( _symbols.TryGetValue( name, out Slot? slot ) ) return slot;
        if ( _parent != null ) return _parent.Find( name, at );
        throw new CompilationException( at, $"Unknown variable '{name}'" );
    }
}
internal sealed record LoopContext( Label Continue, Label Break );
internal sealed record FunctionContext( ValueType Type, Slot? Return, Label Exit );

internal sealed class CodeGenerator
{
    private readonly BlockStmt _root;
    private readonly VmProgram _program = new();
    private readonly Dictionary<string, FunctionStmt> _functions = new( StringComparer.Ordinal );
    private readonly HashSet<string> _activeFunctions = new( StringComparer.Ordinal );
    private readonly Scope _globals = new();
    private int _nextSlot = 2; // slot 0 stores the heap's own address; slot 1 is DEALLOC scratch.
    private const string Base = "grf";

    public CodeGenerator( BlockStmt root ) => _root = root;
    private Slot NewSlot( ValueType type ) => new( type, _nextSlot++ );
    private Label Label( string purpose ) => _program.NewLabel( purpose );
    private void Mark( Label label ) => _program.Mark( label );
    private void Emit( string op, params object[] words ) => _program.Emit( op, words );
    private void Jump( Label target ) => _program.Jump( "jmp", target );
    private void BranchFalse( Label target )
    {
        Emit( "CMP", "acc", "NOREG", 0 );
        _program.Jump( "tjmp", target ); // CMP returns true when ACC == 0.
    }

    public CompileResult Generate()
    {
        foreach ( var fn in _root.Statements.OfType<FunctionStmt>() )
        {
            if ( fn.Name is "print" or "println" or "add" or "alloc" or "free" )
                throw new CompilationException( fn.Location, $"'{fn.Name}' is a reserved builtin" );
            if ( !_functions.TryAdd( fn.Name, fn ) ) throw new CompilationException( fn.Location, $"Duplicate function '{fn.Name}'" );
        }

        Label allocationFailure = Label( "allocation_failed" );
        Label normalExit = Label( "normal_exit" );
        Label exit = Label( "exit" );
        Emit( "ENTRY" );
        // Replaced once all block-local and inlined-function slots are assigned.
        Emit( "ALLOC", "NOREG", new DeferredHeapSize() );
        Emit( "CMP", "rr", "NOREG", 0 );
        _program.Jump( "tjmp", allocationFailure );
        _program.Move( Base, "rr" );
        Emit( "MOV", "DEREF", Base, Base ); // slot 0 points to the root block itself.

        foreach ( var statement in _root.Statements )
        {
            if ( statement is not FunctionStmt )
                GenerateStatement( statement, _globals, null, null );
        }
        Mark( normalExit );
        Emit( "DEALLOC", "DEREF", Base ); // works with both the legacy and the checked VM decoder.
        // Step over the allocation-failure path: the instruction stream has no explicit
        // lengths, so the normal path would otherwise fall straight into it.
        _program.Jump( "jmp", exit );
        Mark( allocationFailure );
        // A failed heap allocation is exceptional. Say so instead of exiting silently,
        // which is what a mismatched native revision looks like from the outside.
        Emit( "STROUT", VmProgram.StringOperand( "vm: heap allocation failed\n" ) );
        Mark( exit );
        Emit( "RET" );
        int heapBytes = checked(_nextSlot * 8);
        var programText = _program.ToAssembly( heapBytes );
        return new CompileResult( programText, _program.WordCount, heapBytes );
    }

    private static bool CompatibleBool( ValueType type ) => type == ValueType.Bool || Types.IsNumeric( type );
    private static void RequireNumber( ValueType type, SourceLocation at )
    {
        if ( !Types.IsNumeric( type ) ) throw new CompilationException( at, "Expected numeric expression" );
    }
    private void MaskToType( ValueType type )
    {
        long? mask = type switch
        {
            ValueType.Byte => 0xff,
            ValueType.Word => 0xffff,
            ValueType.Dword => 0xffffffffL,
            _ => null
        };
        if ( mask.HasValue ) Emit( "AND", "acc", "NOREG", mask.Value );
    }
    private void AddressOf( Slot slot )
    {
        Emit( "ADD", Base, "NOREG", checked(( long )slot.Index * 8) );
        _program.Move( "gre", "acc" );
    }
    private void ReadSlot( Slot slot )
    {
        AddressOf( slot );
        Emit( "MOV", "acc", "DEREF", "gre" );
    }
    private void WriteSlot( Slot slot )
    {
        MaskToType( slot.Type );
        Emit( "PUSH", "acc" );
        AddressOf( slot );
        Emit( "POP", "gra" );
        Emit( "MOV", "DEREF", "gre", "gra" );
        _program.Move( "acc", "gra" );
    }

    private void GenerateStatement( Statement stmt, Scope scope, FunctionContext? function, LoopContext? loop )
    {
        switch ( stmt )
        {
            case BlockStmt block:
                {
                    var child = new Scope( scope );
                    foreach ( var item in block.Statements )
                        GenerateStatement( item, child, function, loop );
                    break;
                }
            case VariableStmt variable:
                {
                    if ( variable.Type == ValueType.Void ) throw new CompilationException( variable.Location, "Variable cannot be void" );
                    ValueType initType;
                    if ( variable.Initializer is not null ) initType = GenerateExpression( variable.Initializer, scope );
                    else
                    {
                        if ( variable.Type == ValueType.Determine ) throw new CompilationException( variable.Location, "determine requires an initializer" );
                        initType = variable.Type;
                        if ( initType == ValueType.String ) Emit( "MOV", "acc", VmProgram.StringOperand( "" ) );
                        else _program.LoadImmediate( "acc", 0 );
                    }
                    ValueType type = variable.Type == ValueType.Determine ? initType : variable.Type;
                    if ( type == ValueType.Void ) throw new CompilationException( variable.Location, "Cannot declare a void variable" );
                    Types.RequireAssignable( type, initType, variable.Location );
                    Slot slot = NewSlot( type );
                    scope.Declare( variable.Name, slot, variable.Location );
                    WriteSlot( slot );
                    break;
                }
            case AssignStmt assignment:
                {
                    Slot slot = scope.Find( assignment.Name, assignment.Location );
                    if ( assignment.Op is "++" or "--" )
                    {
                        RequireNumber( slot.Type, assignment.Location );
                        ReadSlot( slot );
                        Emit( assignment.Op == "++" ? "ADD" : "SUB", "acc", "NOREG", 1 );
                    }
                    else if ( assignment.Op == "=" )
                    {
                        if ( assignment.Value is null ) throw new CompilationException( assignment.Location, "Assignment needs value" );
                        ValueType rhs = GenerateExpression( assignment.Value, scope );
                        Types.RequireAssignable( slot.Type, rhs, assignment.Location );
                    }
                    else
                    {
                        RequireNumber( slot.Type, assignment.Location );
                        ReadSlot( slot );
                        Emit( "PUSH", "acc" );
                        if ( assignment.Value is null ) throw new CompilationException( assignment.Location, "Assignment needs value" );
                        RequireNumber( GenerateExpression( assignment.Value, scope ), assignment.Location );
                        _program.Move( "grc", "acc" );
                        Emit( "POP", "grb" );
                        Emit( assignment.Op switch
                        {
                            "+=" => "ADD",
                            "-=" => "SUB",
                            "*=" => "MUL",
                            "/=" => "DIV",
                            "%=" => "MOD",
                            _ => throw new CompilationException( assignment.Location, $"Unsupported assignment '{assignment.Op}'" )
                        }, "grb", "grc" );
                    }
                    WriteSlot( slot );
                    break;
                }
            case ExpressionStmt expression:
                GenerateExpression( expression.Value, scope );
                break;
            case IfStmt conditional:
                {
                    Label otherwise = Label( "else" );
                    Label end = Label( "endif" );
                    ValueType test = GenerateExpression( conditional.Condition, scope );
                    if ( !CompatibleBool( test ) ) throw new CompilationException( conditional.Location, "Condition must be boolean or numeric" );
                    BranchFalse( otherwise );
                    GenerateStatement( conditional.True, new Scope( scope ), function, loop );
                    Jump( end );
                    Mark( otherwise );
                    if ( conditional.False is not null )
                        GenerateStatement( conditional.False, new Scope( scope ), function, loop );
                    Mark( end );
                    break;
                }
            case WhileStmt condition:
                {
                    Label test = Label( "while_test" ), done = Label( "while_end" );
                    Mark( test );
                    ValueType testType = GenerateExpression( condition.Condition, scope );
                    if ( !CompatibleBool( testType ) ) throw new CompilationException( condition.Location, "Condition must be boolean or numeric" );
                    BranchFalse( done );
                    GenerateStatement( condition.Body, new Scope( scope ), function, new LoopContext( test, done ) );
                    Jump( test );
                    Mark( done );
                    break;
                }
            case ForStmt forLoop:
                {
                    Scope bodyScope = new Scope( scope );
                    if ( forLoop.Initialize is not null ) GenerateStatement( forLoop.Initialize, bodyScope, function, loop );
                    Label test = Label( "for_test" ), update = Label( "for_update" ), done = Label( "for_end" );
                    Mark( test );
                    if ( forLoop.Condition is not null )
                    {
                        ValueType t = GenerateExpression( forLoop.Condition, bodyScope );
                        if ( !CompatibleBool( t ) ) throw new CompilationException( forLoop.Location, "Condition must be boolean or numeric" );
                        BranchFalse( done );
                    }
                    GenerateStatement( forLoop.Body, new Scope( bodyScope ), function, new LoopContext( update, done ) );
                    Mark( update );
                    if ( forLoop.Increment is not null ) GenerateStatement( forLoop.Increment, bodyScope, function, loop );
                    Jump( test );
                    Mark( done );
                    break;
                }
            case BreakStmt b:
                if ( loop is null ) throw new CompilationException( b.Location, "break outside loop" );
                Jump( loop.Break );
                break;
            case ContinueStmt c:
                if ( loop is null ) throw new CompilationException( c.Location, "continue outside loop" );
                Jump( loop.Continue );
                break;
            case ReturnStmt ret:
                {
                    if ( function is null ) throw new CompilationException( ret.Location, "return outside function" );
                    if ( function.Type == ValueType.Void )
                    {
                        if ( ret.Value is not null ) throw new CompilationException( ret.Location, "Void function cannot return a value" );
                    }
                    else
                    {
                        if ( ret.Value is null || function.Return is null ) throw new CompilationException( ret.Location, "Function must return a value" );
                        ValueType type = GenerateExpression( ret.Value, scope );
                        Types.RequireAssignable( function.Type, type, ret.Location );
                        WriteSlot( function.Return );
                    }
                    Jump( function.Exit );
                    break;
                }
            case FunctionStmt fn:
                throw new CompilationException( fn.Location, "Function declarations are only allowed at top level" );
            default: throw new InvalidOperationException( "Unknown statement node" );
        }
    }

    private ValueType GenerateExpression( Expression expr, Scope scope )
    {
        switch ( expr )
        {
            case NumberExpr n:
                _program.LoadImmediate( "acc", n.Number );
                return ValueType.Qword;
            case BoolExpr b:
                _program.LoadImmediate( "acc", b.Value ? 1 : 0 );
                return ValueType.Bool;
            case StringExpr s:
                Emit( "MOV", "acc", VmProgram.StringOperand( s.Text ) );
                return ValueType.String;
            case NameExpr name:
                {
                    Slot slot = scope.Find( name.Name, name.Location );
                    ReadSlot( slot );
                    return slot.Type;
                }
            case UnaryExpr u:
                {
                    ValueType type = GenerateExpression( u.Value, scope );
                    switch ( u.Op )
                    {
                        case "+": RequireNumber( type, u.Location ); return type;
                        case "-":
                            RequireNumber( type, u.Location );
                            _program.Move( "gra", "acc" ); Emit( "SUB", 0, "gra" ); return ValueType.Qword;
                        case "~":
                            RequireNumber( type, u.Location );
                            Emit( "NOT", "acc" ); return ValueType.Qword;
                        case "!":
                            if ( !CompatibleBool( type ) ) throw new CompilationException( u.Location, "! requires bool or number" );
                            Label nonzero = Label( "not_true" ), done = Label( "not_done" );
                            Emit( "CMP", "acc", "NOREG", 0 );
                            _program.Jump( "tjmp", nonzero );
                            _program.LoadImmediate( "acc", 0 );
                            Jump( done );
                            Mark( nonzero );
                            _program.LoadImmediate( "acc", 1 );
                            Mark( done );
                            return ValueType.Bool;
                        default: throw new CompilationException( u.Location, $"Invalid unary operator '{u.Op}'" );
                    }
                }
            case BinaryExpr binary: return GenerateBinary( binary, scope );
            case CallExpr call: return GenerateCall( call, scope );
            default: throw new InvalidOperationException( "Unknown expression node" );
        }
    }

    private ValueType GenerateBinary( BinaryExpr binary, Scope scope )
    {
        string op = binary.Op;
        if ( op is "&&" or "||" )
        {
            Label other = Label( op == "&&" ? "and_false" : "or_true" );
            Label done = Label( "logic_done" );
            ValueType left = GenerateExpression( binary.Left, scope );
            if ( !CompatibleBool( left ) ) throw new CompilationException( binary.Location, "Logical operator needs bool/numeric operands" );
            Emit( "CMP", "acc", "NOREG", 0 );
            _program.Jump( op == "&&" ? "tjmp" : "fjmp", other );
            ValueType right = GenerateExpression( binary.Right, scope );
            if ( !CompatibleBool( right ) ) throw new CompilationException( binary.Location, "Logical operator needs bool/numeric operands" );
            Emit( "CMP", "acc", "NOREG", 0 );
            _program.Jump( op == "&&" ? "tjmp" : "fjmp", other );
            _program.LoadImmediate( "acc", op == "&&" ? 1 : 0 );
            Jump( done );
            Mark( other );
            _program.LoadImmediate( "acc", op == "&&" ? 0 : 1 );
            Mark( done );
            return ValueType.Bool;
        }

        ValueType l = GenerateExpression( binary.Left, scope );
        Emit( "PUSH", "acc" );
        ValueType r = GenerateExpression( binary.Right, scope );
        _program.Move( "grc", "acc" );
        Emit( "POP", "grb" );

        if ( op is "+" or "-" or "*" or "/" or "%" or "&" or "|" or "^" or "<<" or ">>" )
        {
            RequireNumber( l, binary.Location ); RequireNumber( r, binary.Location );
            Emit( op switch
            {
                "+" => "ADD",
                "-" => "SUB",
                "*" => "MUL",
                "/" => "DIV",
                "%" => "MOD",
                "&" => "AND",
                "|" => "OR",
                "^" => "XOR",
                "<<" => "LSHIFT",
                ">>" => "RSHIFT",
                _ => throw new InvalidOperationException()
            }, "grb", "grc" );
            return ValueType.Qword;
        }

        if ( op is "==" or "!=" or ">" or "<" or ">=" or "<=" )
        {
            bool compatible = ( Types.IsNumeric( l ) && Types.IsNumeric( r ) ) || ( l == ValueType.Bool && r == ValueType.Bool );
            if ( !compatible ) throw new CompilationException( binary.Location, "Comparisons require numeric operands or two bools; string content comparison is not implemented" );
            Label yes = Label( "comparison_true" ), done = Label( "comparison_done" );
            if ( op is "==" or "!=" )
            {
                Emit( "CMP", "grb", "grc" );
                _program.Jump( op == "==" ? "tjmp" : "fjmp", yes );
            }
            else if ( op is ">" or "<" )
            {
                Emit( op == ">" ? "GREATER" : "LESS", "grb", "grc" );
                _program.Jump( "tjmp", yes );
            }
            else
            {
                Emit( "CMP", "grb", "grc" );
                _program.Jump( "tjmp", yes );
                Emit( op == ">=" ? "GREATER" : "LESS", "grb", "grc" );
                _program.Jump( "tjmp", yes );
            }
            _program.LoadImmediate( "acc", 0 ); Jump( done );
            Mark( yes ); _program.LoadImmediate( "acc", 1 );
            Mark( done );
            return ValueType.Bool;
        }
        throw new CompilationException( binary.Location, $"Unsupported operator '{op}'" );
    }

    private ValueType GenerateCall( CallExpr call, Scope scope )
    {
        if ( call.Name is "print" or "println" )
        {
            if ( call.Args.Count != 1 && !( call.Name == "println" && call.Args.Count == 0 ) )
                throw new CompilationException( call.Location, $"{call.Name} expects one argument" );
            if ( call.Args.Count == 1 )
            {
                var type = GenerateExpression( call.Args[0], scope );
                if ( type == ValueType.String ) Emit( "STROUT", "acc" );
                else if ( type == ValueType.Bool || Types.IsNumeric( type ) ) Emit( "NUMOUT", "acc" );
                else throw new CompilationException( call.Location, "Unsupported print argument" );
            }
            if ( call.Name == "println" ) Emit( "STROUT", VmProgram.StringOperand( "\n" ) );
            return ValueType.Void;
        }
        if ( call.Name == "add" )
        {
            if ( call.Args.Count != 2 ) throw new CompilationException( call.Location, "add expects two numbers" );
            ValueType left = GenerateExpression( call.Args[0], scope );
            Emit( "PUSH", "acc" );
            ValueType right = GenerateExpression( call.Args[1], scope );
            RequireNumber( left, call.Location ); RequireNumber( right, call.Location );
            _program.Move( "grc", "acc" ); Emit( "POP", "grb" ); Emit( "ADD", "grb", "grc" );
            return ValueType.Qword;
        }
        if ( call.Name == "alloc" )
        {
            if ( call.Args.Count != 1 || call.Args[0] is not NumberExpr amount || amount.Number <= 0 )
                throw new CompilationException( call.Location, "alloc(size) currently requires a positive literal byte count (legacy VM limitation)" );
            Emit( "ALLOC", "NOREG", amount.Number );
            _program.Move( "acc", "rr" );
            return ValueType.Qword;
        }
        if ( call.Name == "free" )
        {
            if ( call.Args.Count != 1 ) throw new CompilationException( call.Location, "free expects one pointer argument" );
            RequireNumber( GenerateExpression( call.Args[0], scope ), call.Location );
            WriteSlot( new Slot( ValueType.Qword, 1 ) );
            AddressOf( new Slot( ValueType.Qword, 1 ) );
            _program.Move( "gra", "acc" );
            Emit( "DEALLOC", "DEREF", "gra" );
            return ValueType.Void;
        }
        if ( !_functions.TryGetValue( call.Name, out var function ) )
            throw new CompilationException( call.Location, $"Unknown function '{call.Name}'" );
        if ( function.Params.Count != call.Args.Count )
            throw new CompilationException( call.Location, $"Function '{call.Name}' expects {function.Params.Count} arguments, got {call.Args.Count}" );
        // Arguments are evaluated in the CALLER's context, so the callee must not be marked
        // active until they have been evaluated. Marking it first makes a call in argument
        // position (f(f(x))) look like recursion to the guard below.
        Scope invocation = new( _globals );
        for ( int i = 0; i < function.Params.Count; i++ )
        {
            var parameter = function.Params[i];
            ValueType type = GenerateExpression( call.Args[i], scope );
            Types.RequireAssignable( parameter.Type, type, call.Args[i].Location );
            Slot slot = NewSlot( parameter.Type );
            invocation.Declare( parameter.Name, slot, parameter.Location );
            WriteSlot( slot );
        }

        if ( !_activeFunctions.Add( call.Name ) )
            throw new CompilationException( call.Location, $"Recursive function expansion is unsupported without a VM call/return convention: '{call.Name}'" );
        try
        {
            // Inline expansion: fresh slots for each static call site, suitable for nested nonrecursive calls.
            // The parent is the GLOBAL scope (lexical binding), not the caller's local scope.
            Slot? returnSlot = function.ReturnType == ValueType.Void ? null : NewSlot( function.ReturnType );
            if ( returnSlot is not null )
            {
                if ( returnSlot.Type == ValueType.String ) Emit( "MOV", "acc", VmProgram.StringOperand( "" ) );
                else _program.LoadImmediate( "acc", 0 );
                WriteSlot( returnSlot );
            }
            Label exit = Label( "return_" + function.Name );
            GenerateStatement( function.Body, invocation, new FunctionContext( function.ReturnType, returnSlot, exit ), null );
            Mark( exit );
            if ( returnSlot is not null ) ReadSlot( returnSlot );
            return function.ReturnType;
        }
        finally { _activeFunctions.Remove( call.Name ); }
    }
}
