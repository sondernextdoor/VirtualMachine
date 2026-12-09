# VMCompiler — modernized compiler for VirtualMachine

A standalone C#/.NET 8 compiler for the original **VMC** language, targeting the **uploaded newer VirtualMachine revision that already includes `ALLOC` and `DEALLOC`**, **without any further native-VM source changes or new opcodes**. The older GitHub `master` VM without these opcodes is not sufficient to execute the generated code.

This is a **new, modular compiler implementation** based on the original language and compiler architecture, *not* a byte-for-byte patch of the original `Compiler.cs`. Original project: <https://github.com/sondernextdoor/VMCompiler>. Native architecture: <https://github.com/sondernextdoor/VirtualMachine>.

## Build

Requires .NET 8 SDK. No NuGet package dependencies (including tests).

```powershell
dotnet build VMCompiler.sln
dotnet run --project tests/VMCompiler.Tests/VMCompiler.Tests.csproj
dotnet run --project src/VMCompiler.Cli/VMCompiler.Cli.csproj -- samples/functions.vmc -o functions.asm
```

On Windows x64, with your **newer existing DLL containing ALLOC and DEALLOC** built and available:

```powershell
# Preferred: checked native export from the previously updated DLL.
dotnet run --project src/VMCompiler.Cli -- samples/functions.vmc -o functions.asm --run --dll .\x64\Release\vm-lib.dll

# Explicit opt-in if the existing DLL only exports legacy unbounded execute.
dotnet run --project src/VMCompiler.Cli -- samples/functions.vmc --legacy-run --dll .\x64\Release\vm-lib.dll
```

**No native VM source or DLL is included or modified.** The optional runtime bridge invokes the existing native exports. **Legacy VM execution is unsafe** on malformed programs: the native interpreter trusts pointers/instruction bounds. Use only with your own trusted bytecode.

## Language supported

- Data types: `byte`, `word`, `dword`, `qword`, `bool`, `string`; `determine` infers from initializer. Byte/word/dword assignment truncates unsigned to 8/16/32 bits; `qword` is signed 64-bit.
- Lexically scoped variables, declaration with optional initial value, runtime reassignment, shadowing, `+=`, `-=`, `*=`, `/=`, `%=`, `++`, `--`.
- Expressions: integer/string/bool literals, arithmetic, comparisons, bitwise operators, logical short-circuiting, shifts, unary `!`, `~`, `-`, parentheses and precedence.
- `if` / `else`, `while`, `for`, nested blocks, `break`, `continue`.
- Named functions: `function f(qword x) returns qword { return x + 1; }`; `void` return type and `return;` supported. Function bodies are *inlined*, so recursion is rejected.
- Builtins: `print(value)`, `println(value)` or `println()`, `add(x,y)`, `alloc(positive_literal_bytes)`, `free(pointer)`. `print` accepts integers, bools and strings. `free` requires a pointer returned by `alloc`; double-free remains the programmer's responsibility in the legacy native VM.
- VMC `//*` comments, `//` comments, and `/*...*/` block comments.
- A source-location-aware syntax/type error for unsupported/invalid forms.

See `samples/` for examples.

## Backend design and compatibility

Compiler output is symbolic VM **text assembly** for your uploaded ISA extension, including one `entry` and one terminating `ret`. Branch offsets are resolved to absolute instruction-word indices, exactly as the native VM expects. The CLI contains its own assembler, with opcode values mirrored from `instruction_set.h`, to support running with an existing `vm-lib.dll` even if the GUI assembler hasn't been updated for `ALLOC` and `DEALLOC`.

Storage: the compiled program issues a single `ALLOC NOREG N` for its variables, stores the allocation pointer in `GRF`, and uses qword-width slots at static offsets. `GRF` is reserved for the heap base. Slot zero holds the root pointer itself; the final `DEALLOC DEREF GRF` releases it. `ACC` is the expression result; `GRA`, `GRB`, `GRC`, `GRE` are scratch registers; the VM stack holds intermediate expression values. `RR` is used for native ALLOC returns. The root heap is released on normal program termination.

The VM’s original `ALLOC NOREG N` and `DEALLOC DEREF reg` forms are intentionally used because they are understood by the uploaded native code and the later checked decoder. An additional heap slot is reserved as an indirection cell for `free`.

**Important:** Standalone `.asm` files are compatible in ISA semantics but older GUI assembler releases may not recognize `alloc`/`dealloc`, and their string tokenization can discard spaces within quoted string literals. The bundled CLI assembler preserves string content and runtime pointers. An `.asm` file with quoted strings is **not** a relocatable bytecode file; strings are allocated by the assembler in the executing process.

## Deliberate limitations (no VM changes)

1. **No recursion or independent compiled calls.** Functions are expanded inline with separate static slots per call site. This works for nested nonrecursive calls and calls inside loops, but not recursive functions. There is no native `CALL` / return-address stack.
2. **No general pointer arithmetic/indexing, dynamic-size allocations, strings-as-mutable-arrays, or string-content comparison.** `alloc` currently accepts a positive compile-time integer literal to work with the original native `ALLOC` decoder. String variables hold string pointers generated by the assembler and can be reassigned.
3. **Function return paths:** a non-void function that falls through without `return` yields its type's default zero/empty string, not an inferred final expression. All return statements are type-checked.
4. **VM error handling remains native.** Division by zero, invalid pointers, double-free, signed integer overflow, and invalid shifts can fault in the legacy interpreter. This compiler does not pretend to sandbox the VM.
5. **Function-inlining overhead.** Large call graphs can generate substantial bytecode. Slots are statically allocated per expanded call site, not stack frames.
6. **Windows .NET interop was not built/tested in the packaging environment.** Compile and test on your Windows machine and run the sample programs against your actual DLL before relying on it.

## Layout

- `src/VMCompiler/Syntax.cs`: lexer, tokens, AST, types, diagnostics.
- `src/VMCompiler/Parser.cs`: recursive descent statements and precedence-based expression parser.
- `src/VMCompiler/Compiler.cs`: semantic checking, lexically scoped symbols, slot allocation, VM code emission.
- `src/VMCompiler/Assembly.cs`: symbolic label resolution and assembler for the unchanged VM instruction values.
- `src/VMCompiler/NativeVmRunner.cs`: opt-in Windows x64 native DLL execution bridge.
- `src/VMCompiler.Cli/Program.cs`: command-line tool.
- `tests/VMCompiler.Tests/Program.cs`: dependency-free compile/assembly tests; no native DLL needed.

## License

No additional license is asserted for the original VMCompiler project; consult the repository owner before redistributing it beyond your own use. This archive contains newly authored compiler implementation files and references the original repository rather than copying its older compiler versions.
