# Virtual Machine

Turing-complete 64-bit virtual machine developed in C++ and C#

![alt text](Media/vm-graphic.png)
![alt text](Media/example.gif)

# Structure & Design

The GUI and assembler are implemented in C# (WPF). The VM is meant to be built as a .dll and loaded into the GUI/client program; from there, necessary functionality is exposed to the GUI.

The virtual_machine class has two nested classes: central_processing_unit and storage. It has a public constructor, two public instance members (_cpu and _storage), and a public static memory member (_ram) shared by all virtual_machine instances. The memory class is defined separately.
(virtual_machine.h/virtual_machine.cpp)

The central_processing_unit class represents the processor of the virtual machine. It contains the logic that receives, interprets, and executes any valid given assembly instructions. The class contains one public method and two public member variables; one of type vm_registers representing the CPU registers and the other a vector of type int64_t representing the stack. In addition, it contains private methods which provide the functionality required to carry out the various computational operations. (virtual_machine.h/central_processing_unit.cpp)

The storage class represents the storage device of the virtual machine. It contains the logic that creates the native file used as the virtual storage device. It contains three public methods and four public member variables; one of type string that contains the path to the native file, one of type fstream that serves as the data stream for the native file, and two of type uint64_t, one that contains the maximum size of the native file and one that contains the number of bytes currently in use by the native file.
(virtual_machine.h/storage.cpp)

The memory class represents the random access memory of the virtual machine. It contains the logic that allocates and deallocates virtual memory on-demand; internally it uses malloc/free, and it contains a vector of a custom data structure called layout, which contains two members: a void pointer to a memory allocation and a size_t containing the size of the specified memory allocation. It exposes alloc/dealloc functionality directly, with two VM opcodes (ALLOC and DEALLOC) supporting its invocation; other memory operations are to be carried out via existing VM instructions and operations contained in central_processing_unit and elsewhere (e.g. MOV).

As mentioned previously, the virtual CPU contains a member variable of type vm_registers. vm_registers is a simple data structure consisting of six 64-bit general purpose registers (GRA-GRF), five 64-bit specialized registers (ACC/accumulator, RR/return register, SP/stack pointer, BP/base pointer and IC/instruction counter) and one boolean flag. In addition, it contains six public methods; three for accessing the lower 32/16/8 bits of a given register, one for returning the proper register when passed an index, one for obtaining a reference to the structure, and one for clearing all registers and flags.
(registers.h/registers.cpp)

A virtual file system is implemented separate from the virtual_machine class. It contains the logic necessary to create, read, write and delete files within the native file (i.e. the VM storage device). Each file is stored as a `name|size|` header followed immediately by its data. The header stores the file name and the size in bytes; the file system derives the data’s start offset from the position after the second `|`. The logic for the virtual file system is located within its own namespace, vm_filesystem. The virtual machine exposes file system functionality via .dll exports.
(file_system.h/file_system.cpp)

Right-clicking on the "REGISTERS" column in the GUI will switch the numerical output from decimal and hexadecimal (and vice-versa).

# Registers & Flags

In total, there are 11 registers and one boolean flag. 


  GRA
  
    General register A. 
    64-bit register used for any given operations.
    
  GRB
  
    General register B. 
    64-bit register used for any given operations.
    
  GRC
  
    General register C. 
    64-bit register used for any given operations.
    
  GRD
  
    General register D. 
    64-bit register used for any given operations.
    
  GRE
  
    General register E. 
    64-bit register used for any given operations.
    
  GRF
  
    General register F. 
    64-bit register used for any given operations.
    
  ACC
  
  
    Accumulator. 
    64-bit register used to store the result of any mathematical calculation 
    e.g. ADD, GRA, 10 would store the result in the accumulator.
    
  RR
  
    Return register. 
    64-bit register that can be used for any given operations.
    Ideally, it should be reserved for storing the return value from any external calls.
    
  SP
  
    Stack pointer. 
    64-bit register that holds a pointer that will always point to the top of the stack. 
    If the stack is empty, it’ll be 0.
    
  BP
  
    Base pointer. 
    64-bit register that holds a pointer that will always point to the bottom of the stack. 
    If the stack is empty, it’ll be 0.
    
  IC
  
    Instruction counter. 
    64-bit register that holds the index of the current 64-bit word in the instruction stream.
    e.g. mov (0) gra (1) grb (2).
    
  Boolean Flag
  
    Boolean flag used in comparison operations.
    

# Instructions
    push
    
      Writes a value to the stack in LIFO order.
      
    pop 
    
      Removes a value from the stack in LIFO order.
      
    mov
    
      Moves a 64-bit value from operand two to operand one. 
      Operand one must be a register or a memory address, and operand two can be anything.
      
    movb
    
      Moves a 8-bit value from operand two to operand one. 
      Operand one must be a register or a memory address, and operand two can be anything.
      
    movw
    
      Moves a 16-bit value from operand two to operand one. 
      Operand one must be a register or a memory address, while operand two can be anything.
      
    movd
    
      Moves a 32-bit value from operand two to operand one. 
      Operand one must be a register or a memory address, while operand two can be anything.
      
    movf
      
      Moves the state of the boolean flag into the desired register or memory location.
      
    cmp
    
      Compares operand one against operand two for equality and sets the boolean flag accordingly.
      
    ret
    
      Ends execution.
      
    add
    
      Adds the first and second operands and stores the value in the accumulator.
      
    sub
    
      Subtracts the first and second operands and stores the value in the accumulator.
      
    mul
    
      Multiplies the first and second operands and stores the value in the accumulator.
      
    div
    
      Divides the first and second operands and stores the value in the accumulator.
      
    mod
    
      Obtains the remainder from the division of operand one and two and stores the value in the accumulator.
      
    inc 
    
      Increments the specified register.
      
    dec
    
      Decrements the specified register.
      
    greater
    
      Compares operand one against operand two.
      Sets the boolean flag according to whether operand one is greater than operand two.
      
    less
    
      Compares operand one against operand two.
      Sets the boolean flag according to whether operand one is less than operand two.
     
    and
      
      Performs a bitwise-AND between the first and second operands.
      Operand one must be a register or a memory address, and operand two can be anything.
      
    or
    
      Performs a bitwise-OR between the first and second operands.
      Operand one must be a register or a memory address, and operand two can be anything.
      
    xor
    
      Performs a bitwise-XOR between the first and second operands.
      Operand one must be a register or a memory address, and operand two can be anything.
      
    not
    
      Performs a bitwise-NOT between the first and second operands.
      Operand one must be a register or a memory address, and operand two can be anything.
      
    lshift
    
      Performs a bitwise-shift (left) between the first and second operands.
      Operand one must be a register or a memory address, and operand two can be anything.
      
    rshift
    
      Performs a bitwise-shift (right) between the first and second operands.
      Operand one must be a register or a memory address, and operand two can be anything.
      
    jmp
    
      Sets the instruction counter to the specified value.
      
    tjmp
    
      Sets the instruction counter to the speicifed value if the boolean flag is true.
      
    fjmp
    
      Sets the instruction counter to the speicifed value if the boolean flag is false.
      
    getc
    
      Reads a character from standard input and writes it to the low byte of the return register (RR), leaving the other bytes unchanged.
      
    strout
    
      Outputs the specified string/char pointer to the console.
      
    numout
    
      Outputs the specified value in decimal to the console.
      
    hexout
    
      Outputs the specified value in hexadecimal to the console.
      
    deref
    
      Instructs the CPU to dereference the next value, be it a register or a literal address.
      
    entry
    
      The starting point of execution. This must be present in any valid asm code.
    
    noreg
    
      Instructs the CPU to treat the next value as a literal. 
      This is only required if the literal matches one of the register representations.
      e.g. MOV, GRA, -0x7E5120 will evaluate to MOV, GRA, GRA
      MOV, GRA, NOREG, -0x7E5120 will move -0x7E5120 into GRA.
      
    stall
    
      Stops execution until the desired time has passed. 
      Takes one operand: a register or literal specifying the duration in milliseconds.
      
    alloc
    
      Allocates virtual memory of the specified size, storing the allocation-address in the return register (RR).
      Operand one must be one of the following: a register containing a valid allocation-size value (e.g. 1024), a valid literal allocation-size value, or a DEREF opcode; if a DEREF opcode is provided, a second operand specifying a register that contains a memory address holding a valid allocation-size value is required.

      
    dealloc
    
      Deallocates/frees virtual memory that was previously allocated via ALLOC.
      Operand one must be one of the following: a register containing the address to the beginning of the previously allocated memory, a literal specifying the address to the beginning of the previously allocated memory, or a DEREF opcode; if a DEREF opcode is provided, a second operand specifying a register that contains a memory address holding the address to the beginning of the previously allocated memory is required.  
    
    accm
    
      Instructs the CPU to copy the value contained in the accumulator register (ACC) to the specified destination.
 	  Operand one must either specify the register to copy the data to, or it must be a DEREF opcode; if a DEREF opcode is provided, a second operand specifyinh the register that holds the destination address must be provided.
      ACCM can only be provided at the end of a supported mathematical operation (ADD, SUB, MUL, DIV, MOD, AND, OR, XOR, NOT, LEFT_SHIFT, and RIGHT_SHIFT). For example, ADD GRA, GRB will add GRB and GRA, then store the sum in the accumulator/acc; ADD GRA, GRB, ACCM GRC will add GRB and GRA, store the sum in the accumulator/acc, then copy the sum to the specified destination, which is the GRC register in this example.

## Quick start: compile and run VMC

[VMCompiler](VMCompiler/README.md) turns `.vmc` source into assembly for this VM. The CLI can also run the generated program against the native Windows x64 DLL. The sample below prints `Hello, world!`.

From the repository root, build the compiler with the .NET 8 SDK. The compiler currently targets `net8.0`, and the optional WPF GUI targets `net5.0-windows`. Microsoft ended support for .NET 8 on November 10, 2026, and for .NET 5 on May 10, 2022. See the [.NET support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core).

```powershell
dotnet build .\VMCompiler\VMCompiler.sln -c Release
if ($LASTEXITCODE -ne 0) { throw "Compiler build failed (exit $LASTEXITCODE)." }
dotnet run --project .\VMCompiler\src\VMCompiler.Cli -c Release --no-build -- .\VMCompiler\samples\hello.vmc -o "$env:TEMP\vm-hello.asm"
```

To run it, open a Visual Studio Developer PowerShell with the C++ desktop build tools installed. Build the DLL, then pass its path to the CLI:

```powershell
$outDir = Join-Path $env:TEMP ('vm-native-' + [guid]::NewGuid().ToString('N'))
msbuild .\VirtualMachine.vcxproj /p:Configuration=Release /p:Platform=x64 "/p:OutDir=$outDir"
if ($LASTEXITCODE -ne 0) { throw "Native VM build failed (exit $LASTEXITCODE)." }
$dll = Join-Path $outDir 'vm-lib.dll'
if (-not (Test-Path -LiteralPath $dll -PathType Leaf)) { throw "Build did not produce $dll." }
dotnet run --project .\VMCompiler\src\VMCompiler.Cli -c Release --no-build -- .\VMCompiler\samples\hello.vmc -o "$env:TEMP\vm-hello.asm" --run --dll $dll
```

The native project defaults to the `v145` toolset. If using the `v143` toolset, add `/p:PlatformToolset=v143` to the MSBuild command, as the repository's CI does. If you already have a DLL from an earlier build, use the DLL from this revision so the compiler and VM agree on the instruction set and checked execution export. Run only trusted programs: checked execution validates instruction bounds but does not isolate host memory. Run the sample from a writable directory; VM initialization can create `storage.vm` there.

See [more VMC examples](VMCompiler/samples/) and the [Windows CI workflow](.github/workflows/ci.yml) for the compiler tests, native execution tests, and GUI DLL packaging check.
