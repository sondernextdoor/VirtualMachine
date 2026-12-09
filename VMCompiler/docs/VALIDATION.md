# Validation and review record

At packaging time, the environment did not have .NET 8 / Roslyn, Visual Studio, or the user's native Windows DLL. **C# compilation and native execution were not performed**. No result in this archive should be represented as a successful Windows runtime test.

Verified locally:

- all 49 distinct `instruction_set.h` enum constants checked against `VmAssembler`'s numeric mapping;
- delimiter/literal sanity checks for all seven new C# files;
- original VM operand forms (`ALLOC NOREG N`, `MOV`, `DEREF`, `PUSH`/`POP`, `CMP`, `TJMP`, `JMP`, `DEALLOC DEREF reg`) manually cross-checked against the native C++ source inspected in the session;
- a self-contained .NET smoke-test console app is provided and includes 20 tests, but these have **not** run in this environment.

To validate on Windows:

```
dotnet build VMCompiler.sln -c Release
dotnet run --project tests/VMCompiler.Tests/VMCompiler.Tests.csproj -c Release
dotnet run --project src/VMCompiler.Cli -- samples/hello.vmc --run --dll <path-to-vm-lib.dll>
dotnet run --project src/VMCompiler.Cli -- samples/control-flow.vmc --run --dll <path-to-vm-lib.dll>
dotnet run --project src/VMCompiler.Cli -- samples/functions.vmc --run --dll <path-to-vm-lib.dll>
```

For legacy DLL, replace `--run` with `--legacy-run` after assessing the risks of its unbounded entrypoint.

Expected sample outputs:

- `hello.vmc`: `Hello, world!` followed by newline
- `functions.vmc`: `3 squared plus 4 squared = 25`
- `control-flow.vmc`: sum of odd squares < 10 = `165`, then iteration 0, 1, 2
- `types.vmc`: `0` then `typed expressions work`
- `memory.vmc`: `allocated temporary block` when allocation succeeds

Requires the newer uploaded CPU with ALLOC/DEALLOC; the older public GitHub master lacks these opcodes. Source compatibility: VMC's original entry/ret assembler shape is maintained, but the compiler has a new API, project layout, and a single standalone assembly output rather than multiple `entry`-terminated fragments. The original repository's historical files were not modified.
