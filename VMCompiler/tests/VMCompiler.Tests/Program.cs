using VMCompiler;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

int passed = 0, failed = 0, skipped = 0;
void Check( string description, Action test )
{
    try { test(); Console.WriteLine( "PASS " + description ); passed++; }
    catch ( Exception e ) { Console.Error.WriteLine( "FAIL " + description + ": " + e.Message ); failed++; }
}
void True( bool condition, string? message = null )
{
    if ( !condition ) throw new Exception( message ?? "Assertion failed" );
}
void Error( string source, string fragment )
{
    try { Compiler.Compile( source ); }
    catch ( CompilationException e ) { True( e.Message.Contains( fragment, StringComparison.OrdinalIgnoreCase ), e.Message ); return; }
    throw new Exception( "Expected compilation failure: " + fragment );
}
void Skip( string description, string reason )
{
    Console.WriteLine( "SKIP " + description + ": " + reason );
    skipped++;
}
void Valid( string source )
{
    CompileResult result = Compiler.Compile( source );
    using var binary = VmAssembler.Assemble( result.Assembly );
    True( binary.Words.Length == result.InstructionWords, "VM word-count differs from resolved instructions" );
    True( binary.Words[0] == VmAssembler.Mnemonics["entry"], "Missing entry" );
    True( binary.Words[^1] == VmAssembler.Mnemonics["ret"], "Missing ret" );
    True( result.HeapBytes >= 16 && result.HeapBytes % 8 == 0 );
    foreach ( string line in result.Assembly.Split( '\n', StringSplitOptions.RemoveEmptyEntries ) )
    {
        string[] words = line.Split( ' ', StringSplitOptions.RemoveEmptyEntries );
        if ( words[0] is "jmp" or "tjmp" or "fjmp" )
        {
            True( words.Length == 3 && words[1] == "noreg", "Branch is not absolute" );
            int address = int.Parse( words[2] );
            True( address >= 0 && address < binary.Words.Length, "Branch target out of range" );
        }
    }
}

// ---------------------------------------------------------------------------
// Compilation validity: the generated assembly is structurally well formed.
//
// These checks deliberately say nothing about what the program computes.
// Execution correctness is covered further down, against the real vm-lib.dll.
// ---------------------------------------------------------------------------

Check( "legacy hello world", () => Valid( "print(\"Hello, world!\");" ) );
Check( "variables and reassignment", () => Valid( "qword x=1; qword y=4; x=x+y*2; print(x);" ) );
Check( "expression precedence, unary and bool", () => Valid( "bool b = !(3+2*4==11); if(b || (3<4 && 4>=4)) { print(42); } else { print(0); }" ) );
Check( "while, for, break and continue", () => Valid( "qword sum=0; for(qword i=0;i<5;i++){ if(i==2)continue; sum+=i; } while(sum<20){ sum++; if(sum>17) break; } print(sum);" ) );
Check( "function calls, nested calls, returns", () => Valid( "function double(qword n) returns qword { return add(n,n); } function quad(qword n) returns qword { return double(double(n)); } qword v=quad(3); println(v);" ) );
Check( "local shadowing", () => Valid( "qword a=1; { qword a=3; print(a); } print(a);" ) );
Check( "strings", () => Valid( "string name=\"VMC\"; print(name); println(\" a\\nline \\\"quoted\\\"\");" ) );
Check( "inferred variables", () => Valid( "determine x=1+2; determine ok=true; x+=3; if(ok){print(x);}" ) );
Check( "alloc and free fixed count", () => Valid( "qword p=alloc(16); free(p);" ) );
Check( "word width ops", () => Valid( "byte a=256; word b=65537; dword c=7; a+=1; print(a); print(b); print(c);" ) );
Check( "runtime recursion prevented", () => Error( "function self(qword x) returns qword { return self(x); } print(self(1));", "Recursive" ) );
Check( "break outside loop", () => Error( "break;", "outside loop" ) );
Check( "undefined symbol", () => Error( "print(missing);", "Unknown variable" ) );
Check( "duplicate declaration", () => Error( "qword a=1; qword a=2;", "Duplicate" ) );
Check( "invalid type", () => Error( "string x=1;", "Cannot assign" ) );
Check( "nested braces error", () => Error( "while(true){print(1);", "Unclosed" ) );
Check( "string comparison explicit unsupported", () => Error( "bool a=\"hello\" == \"world\";", "string" ) );
Check( "runtime calls cannot be recursive", () => Error( "function f() returns qword { return f(); } print(f());", "Recursive" ) );
Check( "assembler signed immediates", () =>
{
    // Both operand forms are legal: an immediate may follow NOREG or stand alone.
    using var code = VmAssembler.Assemble( "entry mov gra noreg -55 ret" );
    True( code.Words.Length == 6 && code.Words[4] == -55, "NOREG-form immediate misplaced" );
    using var bare = VmAssembler.Assemble( "entry mov gra -55 ret" );
    True( bare.Words.Length == 5 && bare.Words[3] == -55, "bare immediate misplaced" );
} );
Check( "quoted string lifetime", () =>
{
    using var code = VmAssembler.Assemble( "entry strout \"Hi\\n\" ret" );
    True( code.Words.Length == 4 && code.Words[2] != 0 );
} );

// ---------------------------------------------------------------------------
// Execution correctness: compile, run against the real vm-lib.dll and compare
// the register state and the program output with values derived from the
// language semantics. Cross-version compatibility is covered as well: the
// canonical DLL only exports execute_checked, so a successful run proves the
// compiler targets the current native interface.
// ---------------------------------------------------------------------------

string? repoRoot = FindRepoRoot();
string? nativeDll = repoRoot is null ? null : NativeDllUnder( repoRoot );
string? cliDll = repoRoot is null ? null : CliDllUnder( repoRoot );

if ( nativeDll is null ) Console.WriteLine( "warning: x64/Release/vm-lib.dll not found; execution checks are skipped." );
if ( cliDll is null ) Console.WriteLine( "warning: VMCompiler.Cli build output not found; CLI output checks are skipped." );

// The native VM creates storage.vm in the working directory of its host process.
string scratch = Path.Combine( Path.GetTempPath(), "vmc-tests-" + Guid.NewGuid().ToString( "N" ) );
Directory.CreateDirectory( scratch );
Directory.SetCurrentDirectory( scratch );

void CheckNative( string description, Action test )
{
    if ( nativeDll is null ) { Skip( description, "native vm-lib.dll not found" ); return; }
    Check( description, test );
}
void CheckCli( string description, Action test )
{
    if ( nativeDll is null ) { Skip( description, "native vm-lib.dll not found" ); return; }
    if ( cliDll is null ) { Skip( description, "VMCompiler.Cli build output not found" ); return; }
    Check( description, test );
}

CheckNative( "native DLL exports the current interface", () =>
{
    // Pin the native revision the compiler targets. A DLL from another revision is
    // reported here instead of failing later with an unrelated symptom.
    nint handle = NativeLibrary.Load( nativeDll! );
    try
    {
        string[] required =
        {
            "initialize_vm", "reset_cpu", "execute_checked", "get_stack",
            "create_file", "write_file", "read_file", "delete_file", "clear_file",
            "get_file_size", "get_file_array", "free_file_array",
        };
        foreach ( string export in required )
        {
            True( NativeLibrary.TryGetExport( handle, export, out _ ), $"the native DLL is missing the '{export}' export" );
        }
        // The unbounded legacy entry point must not come back: the compiler targets the checked interface.
        True( !NativeLibrary.TryGetExport( handle, "execute", out _ ), "the legacy unbounded 'execute' export must not be present" );
    }
    finally { NativeLibrary.Free( handle ); }
} );
CheckNative( "execution: operator precedence is honoured", () =>
{
    // 1 + 2 * 3 == 7, not 9.
    NativeVmRunner.VmRegisters r = RunNative( "qword x = 1 + 2 * 3; qword result = x;" );
    True( r.ACC == 7, $"expected ACC 7, got {r.ACC}" );
} );
CheckNative( "execution: signed immediates survive the assembler", () =>
{
    NativeVmRunner.VmRegisters r = RunNative( "qword x = -55; qword result = x;" );
    True( r.ACC == -55, $"expected ACC -55, got {r.ACC}" );
} );
CheckNative( "execution: function call returns the right value", () =>
{
    NativeVmRunner.VmRegisters r = RunNative( "function double(qword n) returns qword { return add(n,n); } qword result = double(21);" );
    True( r.ACC == 42, $"expected ACC 42, got {r.ACC}" );
} );
CheckNative( "execution: nested call in argument position is not recursion", () =>
{
    NativeVmRunner.VmRegisters r = RunNative( "function double(qword n) returns qword { return add(n,n); } qword result = double(double(3));" );
    True( r.ACC == 12, $"expected ACC 12, got {r.ACC}" );
} );
CheckNative( "execution: narrow types truncate their assigned value", () =>
{
    True( RunNative( "byte a = 256; qword result = a;" ).ACC == 0, "byte 256 should mask to 0" );
    True( RunNative( "word b = 65537; qword result = b;" ).ACC == 1, "word 65537 should mask to 1" );
    True( RunNative( "dword c = 7; qword result = c;" ).ACC == 7, "dword 7 should stay 7" );
} );
CheckNative( "execution: heap allocation yields a usable pointer", () =>
{
    NativeVmRunner.VmRegisters r = RunNative( "qword p = alloc(16); qword result = p;" );
    True( r.RR != 0, "expected a non-null allocation result in RR" );
    True( r.ACC == r.RR, $"expected ACC to mirror the allocation result ({r.RR}), got {r.ACC}" );
} );
CheckCli( "execution: program output reaches stdout", () =>
{
    ( string stdout, string stderr, int exitCode ) = RunCli( "println(\"Hello, world!\");" );
    True( exitCode == 0, $"CLI exited {exitCode}: {stderr}" );
    True( Normalize( stdout ) == "Hello, world!\n", $"unexpected stdout: '{stdout}'" );
} );
CheckCli( "execution: string escapes survive the round trip", () =>
{
    ( string stdout, string stderr, int exitCode ) = RunCli( "println(\"a\\nline \\\"quoted\\\"\");" );
    True( exitCode == 0, $"CLI exited {exitCode}: {stderr}" );
    True( Normalize( stdout ) == "a\nline \"quoted\"\n", $"unexpected stdout: '{stdout}'" );
} );
CheckCli( "execution: masked widths print their truncated values", () =>
{
    ( string stdout, string stderr, int exitCode ) = RunCli( "byte a=256; word b=65537; dword c=7; println(a); println(b); println(c);" );
    True( exitCode == 0, $"CLI exited {exitCode}: {stderr}" );
    True( Normalize( stdout ) == "0\n1\n7\n", $"unexpected stdout: '{stdout}'" );
} );
CheckCli( "execution: nested loops accumulate the right total", () =>
{
    // sum over i,j in [0,3) of (i*10+j) == 99
    ( string stdout, string stderr, int exitCode ) = RunCli( "qword total=0; for(qword i=0;i<3;i++){ for(qword j=0;j<3;j++){ total += i*10+j; } } println(total);" );
    True( exitCode == 0, $"CLI exited {exitCode}: {stderr}" );
    True( Normalize( stdout ) == "99\n", $"unexpected stdout: '{stdout}'" );
} );
CheckCli( "execution: shadowed locals restore the outer value", () =>
{
    ( string stdout, string stderr, int exitCode ) = RunCli( "qword a=1; { qword a=3; println(a); } println(a);" );
    True( exitCode == 0, $"CLI exited {exitCode}: {stderr}" );
    True( Normalize( stdout ) == "3\n1\n", $"unexpected stdout: '{stdout}'" );
} );
CheckCli( "execution: break and continue shape the result", () =>
{
    // 0+1+3+4 == 8, then the while loop runs up to 18 before breaking.
    ( string stdout, string stderr, int exitCode ) = RunCli( "qword sum=0; for(qword i=0;i<5;i++){ if(i==2)continue; sum+=i; } while(sum<20){ sum++; if(sum>17) break; } println(sum);" );
    True( exitCode == 0, $"CLI exited {exitCode}: {stderr}" );
    True( Normalize( stdout ) == "18\n", $"unexpected stdout: '{stdout}'" );
} );
CheckCli( "execution: nested call in argument position", () =>
{
    ( string stdout, string stderr, int exitCode ) = RunCli( "function double(qword n) returns qword { return add(n,n); } println(double(double(3)));" );
    True( exitCode == 0, $"CLI exited {exitCode}: {stderr}" );
    True( Normalize( stdout ) == "12\n", $"unexpected stdout: '{stdout}'" );
} );
CheckCli( "execution: heap allocation is observable and freeable", () =>
{
    ( string stdout, string stderr, int exitCode ) = RunCli( "qword p=alloc(16); if(p != 0){ println(\"allocated\"); } free(p);" );
    True( exitCode == 0, $"CLI exited {exitCode}: {stderr}" );
    True( Normalize( stdout ) == "allocated\n", $"unexpected stdout: '{stdout}'" );
} );
CheckCli( "execution: CLI reports the register state of the checked run", () =>
{
    ( string stdout, string stderr, int exitCode ) = RunCli( "qword x = 6 * 7; qword result = x;" );
    True( exitCode == 0, $"CLI exited {exitCode}: {stderr}" );
    Match match = MatchVmReturned( stderr );
    True( match.Groups[2].Value == "42", $"expected ACC 42, got {match.Groups[2].Value}" );
} );
CheckCli( "a DLL from another revision is reported, not silently ignored", () =>
{
    // Any DLL that is not a virtual machine stands in for a mismatched revision:
    // the CLI must name the problem instead of running nothing.
    string notAVirtualMachine = Path.Combine( Environment.SystemDirectory, "kernel32.dll" );
    True( File.Exists( notAVirtualMachine ), "kernel32.dll was not found" );
    ( string stdout, string stderr, int exitCode ) = RunCli( "println(\"x\");", notAVirtualMachine );
    True( exitCode != 0, "the CLI should refuse to run against a DLL that is not a virtual machine" );
    True( stderr.Contains( "not a compatible virtual machine build", StringComparison.OrdinalIgnoreCase ),
        $"unexpected diagnostic: {stderr}" );
} );

Console.WriteLine( $"{passed} passed, {failed} failed" + ( skipped > 0 ? $", {skipped} skipped" : "" ) );

// Leave no scratch directory behind (it holds the native VM's storage.vm).
// The scratch directory is this process's working directory, and Windows refuses
// to delete the working directory of a running process.
Directory.SetCurrentDirectory( Path.GetTempPath() );
try { Directory.Delete( scratch, recursive: true ); }
catch ( IOException ) { }
catch ( UnauthorizedAccessException ) { }

return failed == 0 ? 0 : 1;

// ---------------------------------------------------------------------------
// Helpers for the execution checks.
// ---------------------------------------------------------------------------

string? FindRepoRoot()
{
    DirectoryInfo? directory = new( AppContext.BaseDirectory );
    while ( directory is not null )
    {
        if ( File.Exists( Path.Combine( directory.FullName, "VirtualMachine.sln" ) ) &&
             Directory.Exists( Path.Combine( directory.FullName, "VMCompiler" ) ) )
        {
            return directory.FullName;
        }
        directory = directory.Parent;
    }
    return null;
}

string? NativeDllUnder( string root )
{
    string path = Path.Combine( root, "x64", "Release", "vm-lib.dll" );
    return File.Exists( path ) ? path : null;
}

string? CliDllUnder( string root )
{
    string active = AppContext.BaseDirectory.Contains( "Release", StringComparison.OrdinalIgnoreCase ) ? "Release" : "Debug";
    foreach ( string configuration in new[] { active, active == "Release" ? "Debug" : "Release" } )
    {
        string path = Path.Combine( root, "VMCompiler", "src", "VMCompiler.Cli", "bin", configuration, "net8.0", "VMCompiler.Cli.dll" );
        if ( File.Exists( path ) ) return path;
    }
    return null;
}

NativeVmRunner.VmRegisters RunNative( string source )
{
    CompileResult program = Compiler.Compile( source );
    return NativeVmRunner.Run( program.Assembly, nativeDll!, allowLegacy: false );
}

( string stdout, string stderr, int exitCode ) RunCli( string source, string? dll = null )
{
    string work = Path.Combine( Path.GetTempPath(), "vmc-e2e-" + Guid.NewGuid().ToString( "N" ) );
    Directory.CreateDirectory( work );
    try
    {
        string sourcePath = Path.Combine( work, "program.vmc" );
        File.WriteAllText( sourcePath, source );
        ProcessStartInfo start = new( DotnetPath() )
        {
            WorkingDirectory = work,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        start.ArgumentList.Add( cliDll! );
        start.ArgumentList.Add( sourcePath );
        start.ArgumentList.Add( "-o" );
        start.ArgumentList.Add( Path.Combine( work, "program.asm" ) );
        start.ArgumentList.Add( "--run" );
        start.ArgumentList.Add( "--dll" );
        start.ArgumentList.Add( dll ?? nativeDll! );
        using Process process = Process.Start( start ) ?? throw new InvalidOperationException( "Could not start the CLI process." );
        string stdout = process.StandardOutput.ReadToEnd();
        string stderr = process.StandardError.ReadToEnd();
        process.WaitForExit();
        return ( stdout, stderr, process.ExitCode );
    }
    finally
    {
        try { Directory.Delete( work, recursive: true ); }
        catch ( IOException ) { }
        catch ( UnauthorizedAccessException ) { }
    }
}

string DotnetPath()
{
    string? process = Environment.ProcessPath;
    if ( process is not null && Path.GetFileNameWithoutExtension( process ).Equals( "dotnet", StringComparison.OrdinalIgnoreCase ) )
    {
        return process;
    }
    return "dotnet";
}

string Normalize( string text ) => text.Replace( "\r\n", "\n" );

Match MatchVmReturned( string stderr )
{
    Match match = Regex.Match( stderr, @"VM returned: RR=(-?\d+) ACC=(-?\d+) IC=(\d+) Flag=(\d+)" );
    True( match.Success, "CLI did not report VM register state:\n" + stderr );
    return match;
}
