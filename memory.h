#pragma once
#include "registers.h"
#include <cstdlib>

class memory
{
public:

	struct layout
	{
		void* address{ nullptr };
		size_t size{ 0 };
	};

	memory() = default;
	~memory() { clear(); }
	memory( const memory& ) = delete;
	memory& operator=( const memory& ) = delete;

	void* allocate( size_t size );
	bool deallocate( void* address ) noexcept;
	void clear() noexcept;

private:
	std::vector<layout> _memory{};
};