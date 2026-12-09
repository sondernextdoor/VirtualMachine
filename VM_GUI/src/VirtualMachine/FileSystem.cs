using System;
using System.Collections.Generic;
using System.Windows.Controls;
using System.Runtime.InteropServices;

namespace VirtualMachine
{
	public class FileSystem
	{
		public const int maxPath = 260;

		[StructLayout( LayoutKind.Sequential, CharSet = CharSet.Ansi, Pack = 8 )]
		public struct File
		{
			[MarshalAs( UnmanagedType.ByValTStr, SizeConst = maxPath )]
			public string name;
			public ulong start;
			public ulong size;
			public ulong metadataSize;
		}

		[DllImport( "vm-lib.dll", EntryPoint = "create_file", CallingConvention = CallingConvention.StdCall )]
		[return: MarshalAs( UnmanagedType.I1 )] static extern bool CreateFileVM( IntPtr name );
		[DllImport( "vm-lib.dll", EntryPoint = "read_file", CallingConvention = CallingConvention.StdCall )]
		[return: MarshalAs( UnmanagedType.I1 )] static extern bool ReadFileVM( IntPtr name, IntPtr buffer, ulong size, ulong offset );
		[DllImport( "vm-lib.dll", EntryPoint = "write_file", CallingConvention = CallingConvention.StdCall )]
		[return: MarshalAs( UnmanagedType.I1 )] static extern bool WriteFileVM( IntPtr name, IntPtr buffer, ulong size, ulong offset );
		[DllImport( "vm-lib.dll", EntryPoint = "delete_file", CallingConvention = CallingConvention.StdCall )]
		[return: MarshalAs( UnmanagedType.I1 )] static extern bool DeleteFileVM( IntPtr name );
		[DllImport( "vm-lib.dll", EntryPoint = "clear_file", CallingConvention = CallingConvention.StdCall )]
		[return: MarshalAs( UnmanagedType.I1 )] static extern bool ClearFileVM( IntPtr name );
		[DllImport( "vm-lib.dll", EntryPoint = "get_file_array", CallingConvention = CallingConvention.StdCall )] static extern IntPtr GetFileArrayVM( out ulong size );
		[DllImport( "vm-lib.dll", EntryPoint = "free_file_array", CallingConvention = CallingConvention.StdCall )] static extern void FreeFileArrayVM();

		static public ListBox fileList = new();
		static public List<File> fileTable = new();

		static public bool TryGetFileTableEntry( string fileName, out File fileTableEntry )
		{
			foreach ( File file in fileTable )
				if ( file.name == fileName ) { fileTableEntry = file; return true; }
			fileTableEntry = default;
			return false;
		}

		// Count actual ANSI bytes, not UTF-16 characters.
		static private int ByteLength( IntPtr text )
		{
			int length = 0;
			while ( Marshal.ReadByte( text, length ) != 0 ) length = checked( length + 1 );
			return length;
		}

		static private bool WithName( string name, Func<IntPtr, bool> operation )
		{
			if ( string.IsNullOrWhiteSpace( name ) || name.Contains( '\0' ) || name.Contains( '|' ) ) return false;
			IntPtr ptr = Marshal.StringToHGlobalAnsi( name );
			try { return ByteLength( ptr ) < maxPath && operation( ptr ); }
			finally { Marshal.FreeHGlobal( ptr ); }
		}

		static public bool CreateFile( string name ) => WithName( name, CreateFileVM );
		static public bool DeleteFile( string name ) => WithName( name, DeleteFileVM );
		static public bool ClearFile( string name ) => WithName( name, ClearFileVM );

		static public bool WriteFile( string name, string buffer, ulong offset = 0 )
		{
			if ( buffer == null || buffer.Contains( '\0' ) ) return false;
			if ( buffer.EndsWith( '\r' ) ) buffer = buffer[..^1];
			return WithName( name, fileName =>
			{
				IntPtr data = Marshal.StringToHGlobalAnsi( buffer );
				try { return WriteFileVM( fileName, data, ( ulong )ByteLength( data ), offset ); }
				finally { Marshal.FreeHGlobal( data ); }
			});
		}

		static public string ReadFile( string name, ulong size, ulong offset = 0 )
		{
			if ( size > int.MaxValue ) throw new ArgumentOutOfRangeException( nameof( size ) );
			int length = ( int )size;
			string result = string.Empty;
			bool success = WithName( name, fileName =>
			{
				IntPtr buffer = Marshal.AllocHGlobal( Math.Max( 1, length ) );
				try
				{
					if ( !ReadFileVM( fileName, buffer, size, offset ) ) return false;
					if ( length != 0 ) result = Marshal.PtrToStringAnsi( buffer, length );
					return true;
				}
				finally { Marshal.FreeHGlobal( buffer ); }
			});
			if ( !success ) throw new InvalidOperationException( "Unable to read file: " + name );
			return result;
		}

		static public List<File> UpdateFileTable()
		{
			List<File> snapshot = new();
			IntPtr fileArray = GetFileArrayVM( out ulong size );
			try
			{
				if ( size > ( ulong )( int.MaxValue / IntPtr.Size ) || ( size != 0 && fileArray == IntPtr.Zero ) )
					throw new InvalidOperationException( "Invalid native file table." );
				for ( int i = 0; ( ulong )i < size; i++ )
				{
					IntPtr entry = Marshal.ReadIntPtr( fileArray, i * IntPtr.Size );
					if ( entry == IntPtr.Zero ) throw new InvalidOperationException( "Invalid native file entry." );
					snapshot.Add( Marshal.PtrToStructure<File>( entry ) );
				}
			}
			finally { FreeFileArrayVM(); }

			object selected = fileList.SelectedItem;
			fileTable.Clear();
			fileTable.AddRange( snapshot );
			fileList.Items.Clear();
			foreach ( File file in fileTable ) fileList.Items.Add( file.name );
			if ( selected != null && fileList.Items.Contains( selected ) ) fileList.SelectedItem = selected;
			return fileTable;
		}
	}
}
