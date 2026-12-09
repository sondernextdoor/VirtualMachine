#include "memory.h"
#include <algorithm>

void* memory::allocate( size_t size )
{
	if ( size == 0 )
	{
		return nullptr;
	}

	void* address = std::malloc( size );

	if ( address == nullptr )
	{
		return nullptr;
	}

	try 
	{ 
		_memory.push_back( { address, size } ); 
	}
	catch ( ... ) 
	{ 
		std::free( address ); 
		throw; 
	}

	return address;
}

bool memory::deallocate( void* address ) noexcept
{
	if ( address == nullptr )
	{
		return true;
	}

	auto it = std::find_if( 
		_memory.begin(), _memory.end(), [&] ( const layout& block ) 
		{ 
			return block.address == address; 
		} 
	);

	if ( it == _memory.end() )
	{
		return false;
	}

	std::free( it->address );
	_memory.erase( it );

	return true;
}

void memory::clear() noexcept
{
	for ( const auto& block : _memory )
	{
		std::free( block.address );
	}

	_memory.clear();
}