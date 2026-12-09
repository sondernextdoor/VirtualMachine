using System.Runtime.InteropServices;

namespace VMCompiler;

/// <summary>Optional Windows x64 bridge to an UNMODIFIED vm-lib.dll. Unsafe/trusted bytecode only.</summary>
public static class NativeVmRunner
{
    [StructLayout( LayoutKind.Explicit, Size = 96 )]
    public struct VmRegisters
    {
        [FieldOffset( 0 )] public long GRA;
        [FieldOffset( 8 )] public long GRB;
        [FieldOffset( 16 )] public long GRC;
        [FieldOffset( 24 )] public long GRD;
        [FieldOffset( 32 )] public long GRE;
        [FieldOffset( 40 )] public long GRF;
        [FieldOffset( 48 )] public long ACC;
        [FieldOffset( 56 )] public long RR;
        [FieldOffset( 64 )] public long SP;
        [FieldOffset( 72 )] public long BP;
        [FieldOffset( 80 )] public long IC;
        [FieldOffset( 88 )] public byte BooleanFlag;
    }

    [UnmanagedFunctionPointer( CallingConvention.StdCall )]
    [return: MarshalAs( UnmanagedType.I1 )]
    private delegate bool ExecuteChecked( [In] long[] words, ulong count, out VmRegisters result );

    [UnmanagedFunctionPointer( CallingConvention.StdCall )]
    private delegate VmRegisters ExecuteLegacy( [In] long[] words );

    public static VmRegisters Run( string assembly, string dllPath, bool allowLegacy = false )
    {
        if ( !OperatingSystem.IsWindows() || !Environment.Is64BitProcess )
            throw new PlatformNotSupportedException( "The existing VM DLL requires Windows x64" );
        using var image = VmAssembler.Assemble( assembly );
        if ( image.Words.Length == 0 ) throw new InvalidOperationException( "Empty program" );
        nint dll = NativeLibrary.Load( Path.GetFullPath( dllPath ) );
        try
        {
            if ( NativeLibrary.TryGetExport( dll, "execute_checked", out nint ptr ) )
            {
                var checkedExecute = Marshal.GetDelegateForFunctionPointer<ExecuteChecked>( ptr );
                if ( !checkedExecute( image.Words, ( ulong )image.Words.Length, out VmRegisters result ) )
                    throw new InvalidOperationException( "vm-lib.dll rejected the instruction stream" );
                return result;
            }

            // No checked entry point: report which native revision was supplied instead of
            // failing later with an unrelated error (or, with --legacy-run, doing nothing).
            bool hasLegacy = NativeLibrary.TryGetExport( dll, "execute", out nint legacyPtr );
            if ( !allowLegacy )
            {
                throw new NotSupportedException( hasLegacy
                    ? "This vm-lib.dll does not export 'execute_checked'; it exposes the older unbounded 'execute' entry point. It is a different native revision - rebuild it from the current sources, or pass --legacy-run to opt into the unbounded entry point."
                    : "This vm-lib.dll exports neither 'execute_checked' nor 'execute'; it is not a compatible virtual machine build." );
            }
            if ( !hasLegacy )
                throw new EntryPointNotFoundException( "No execute_checked or execute export" );
            var legacyExecute = Marshal.GetDelegateForFunctionPointer<ExecuteLegacy>( legacyPtr );
            return legacyExecute( image.Words );
        }
        finally { NativeLibrary.Free( dll ); }
    }
}
