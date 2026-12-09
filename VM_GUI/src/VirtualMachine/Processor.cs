using System;
using System.Runtime.InteropServices;

namespace VirtualMachine
{
	unsafe public static class CPU
	{
		[DllImport( "vm-lib.dll", EntryPoint = "initialize_vm", CallingConvention = CallingConvention.StdCall )] private static extern void InitializeVM();
		[DllImport( "vm-lib.dll", EntryPoint = "reset_cpu", CallingConvention = CallingConvention.StdCall )] private static extern void ResetCPU();
		[DllImport( "vm-lib.dll", EntryPoint = "execute_checked", CallingConvention = CallingConvention.StdCall )]
		[return: MarshalAs( UnmanagedType.I1 )]
		private static extern bool ExecuteVM( long* instructions, ulong count, out Registers registers );
		[DllImport( "vm-lib.dll", EntryPoint = "get_stack", CallingConvention = CallingConvention.StdCall )] private static extern IntPtr GetStackVM( out ulong size );

		[StructLayout( LayoutKind.Sequential, Pack = 8 )]
		public struct Registers
		{
			public long GRA;
			public long GRB;
			public long GRC;
			public long GRD;
			public long GRE;
			public long GRF;
			public long accumulator;
			public long RR;
			public long SP;
			public long BP;
			public long IC;
			private byte flag;
			public bool booleanFlag => flag != 0;
		}

		static public void Initialize() => InitializeVM();
		static public void Reset() => ResetCPU();

		static public Registers Execute( long[] instructions )
		{
			if ( instructions == null || instructions.Length == 0 )
				throw new ArgumentException( "No instructions to execute." );

			fixed ( long* words = instructions )
			{
				if ( !ExecuteVM( words, ( ulong )instructions.LongLength, out Registers registers ) )
					throw new InvalidOperationException( "VM execution failed (invalid instruction range or native error)." );
				return registers;
			}
		}

		static public long[] GetStack()
		{
			IntPtr stack = GetStackVM( out ulong size );
			if ( size == 0 ) return Array.Empty<long>();
			if ( stack == IntPtr.Zero || size > int.MaxValue )
				throw new InvalidOperationException( "Invalid native stack." );
			long[] copy = new long[( int )size];
			Marshal.Copy( stack, copy, 0, copy.Length );
			return copy;
		}
	}
}
