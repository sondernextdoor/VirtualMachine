#include "file_system.h"
#include <cstddef>
#include <cstring>

static_assert( sizeof( vm_registers ) == 96 && offsetof( vm_registers, boolean_flag ) == 88 );
static_assert( sizeof( vm_filesystem::file ) == 288 && offsetof( vm_filesystem::file, start ) == 264 );

bool __stdcall DllMain( void* module_handle, uint32_t reason, void* reserved )
{
    return true;
}

extern "C"
{
    static virtual_machine vm{ virtual_machine() };
    static std::vector<vm_filesystem::file> file_snapshot{};
    static std::vector<vm_filesystem::file*> file_array{};

    __declspec( dllexport ) void __stdcall initialize_vm()
    {
        _iobuf* stream = nullptr;
        freopen_s( &stream, "CONIN$", "r", stdin );
        freopen_s( &stream, "CONOUT$", "w", stdout );
        freopen_s( &stream, "CONOUT$", "w", stderr );
    }


    __declspec( dllexport ) void __stdcall reset_cpu()
    {
        vm._cpu.registers.clear();
        vm._cpu.stack.clear();
        virtual_machine::_ram.clear();
    }

    __declspec( dllexport ) bool __stdcall execute_checked( int64_t* instructions, uint64_t count, vm_registers* result )
    {
        if ( result == nullptr ) return false;
        *result = {};
        reset_cpu();
        if ( instructions == nullptr || count == 0 || count > INT64_MAX ) return false;
        try
        {
            *result = vm._cpu.execute( instructions, false, 0, count );
            return true;
        }
        catch ( ... )
        {
            reset_cpu();
            return false;
        }
    }

    __declspec( dllexport ) int64_t* __stdcall get_stack( uint64_t* out_size )
    {
        if ( out_size != nullptr ) *out_size = vm._cpu.stack.size();
        return vm._cpu.stack.data();
    }
}

// Prevent C++ exceptions from crossing the P/Invoke boundary; always close the stream.
template<class F> static bool file_operation( F operation )
{
    try
    {
        bool success = operation();
        vm._storage.close_stream();
        return success;
    }
    catch ( ... )
    {
        vm._storage.close_stream();
        return false;
    }
}

static bool valid_name( const char* name )
{
    return name && *name && std::strlen( name ) < vm_filesystem::max_path && !std::strchr( name, '|' );
}

extern "C"
{
    __declspec( dllexport ) bool __stdcall create_file( const char* name )
    {
        return valid_name( name ) && file_operation( [&] { return vm_filesystem::create_file( name ); } );
    }

    __declspec( dllexport ) bool __stdcall write_file( const char* name, const char* buffer, uint64_t size, uint64_t offset )
    {
        return valid_name( name ) && buffer && file_operation( [&] { return vm_filesystem::write_file( name, buffer, size, offset ); } );
    }

    __declspec( dllexport ) bool __stdcall read_file( const char* name, char* buffer, uint64_t size, uint64_t offset )
    {
        return valid_name( name ) && buffer && file_operation( [&] { return vm_filesystem::read_file( name, buffer, size, offset ); } );
    }

    __declspec( dllexport ) bool __stdcall delete_file( const char* name )
    {
        return valid_name( name ) && file_operation( [&] { return vm_filesystem::delete_file( name ); } );
    }

    __declspec( dllexport ) bool __stdcall clear_file( const char* name )
    {
        return valid_name( name ) && file_operation( [&] { return vm_filesystem::clear_file( name ); } );
    }

    __declspec( dllexport ) uint64_t __stdcall get_file_size( const char* name )
    {
        return valid_name( name ) ? vm_filesystem::get_file_size( name ) : 0;
    }

    __declspec( dllexport ) void __stdcall free_file_array()
    {
        file_array.clear();
        file_snapshot.clear();
    }

    __declspec( dllexport ) void* __stdcall get_file_array( uint64_t* out_table_size )
    {
        if ( out_table_size == nullptr ) return nullptr;
        free_file_array();
        *out_table_size = UINT64_MAX;
        try
        {
            file_snapshot = vm_filesystem::get_file_table();
            file_array.reserve( file_snapshot.size() );
            for ( auto& file : file_snapshot ) file_array.push_back( &file );
            *out_table_size = file_array.size();
            return file_array.data();
        }
        catch ( ... )
        {
            free_file_array();
            return nullptr;
        }
    }
}