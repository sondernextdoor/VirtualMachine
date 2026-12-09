# Nimzo Chess Engine (Juno)

Nimzo (Juno) is a proprietary, self-trained chess engine developed mainly in C++, combining classical game-tree search with hardware-optimized neural-network evaluation. 

Its architecture includes 64-bit bitboards, precomputed magic bitboards, alpha-beta/negamax search, iterative deepening, quiescence search, Zobrist hashing, transposition tables, and a quantized, incrementally updated AVX-512/VNNI-optimized NNUE evaluator with AVX2 acceleration and lightweight scalar/SSE2 compatibility fallbacks, including for AVX1-only CPUs (note: fallbacks/compatability are build-dependent; retained v53 requires AVX-512/VNNI support).

It supports the Universal Chess Interface (UCI) protocol and provides an interactive command-line interface.

It uses automated correctness tests, perft benchmarks, legal-move verification, NNUE consistency checks, sanitizer testing, UCI protocol tests, and statistically controlled engine matches.

It's a 64-bit, Windows-native (x86-64) engine with *foundational* Linux support/portability, though an actual Linux build/port has not been verified.

## Existing Architecture And Features

- Core engine:	C++17, MSVC, bitboards, magic-bitboard attacks.
- Move generation: Legal move generation, filtering, move validation.
- Search: Negamax, alpha-beta, Principal Variation Search (PVS).
- Search control: Iterative deepening, aspiration windows, transposition tables, null-move pruning, reverse futility, Late Move Reductions (LMR).
- Tactical search: Quiescence search, Static Exchange Evaluation (SEE).
- Move ordering: Killer moves, history heuristics.
- Parallelism: Lazy SMP.
- Evaluation: Incremental NNUE v2.
- Endgame: Optional Syzygy tablebase integration.
- Interface: UCI protocol.
- Training: Python-based NNUE training and quantization-aware training.
- Experimentation: Regression testing, teacher-generated datasets, SPRT.

## NNUE Architecture

- 16 mirrored king buckets.
- 512 hidden channels per perspective.
- Eight material-dependent output heads.
- Incremental accumulator updates.
- SIMD-optimized inference.
- Quantization-aware training (QAT).
- Geometry-selected NNUE model; the geometry transformation is folded into the standard NIMZOV2 feature weights.

## Testing And Benchmarking Architecture

- Move generation: Differential verification.
- NNUE: Evaluation and accumulator differential tests.
- Memory safety: AddressSanitizer.
- UCI: Protocol and command validation.
- Regression: Position and engine-behavior regression.
- Strength: Fastchess and SPRT infrastructure.
- Training: Dataset validation and model verification.
- Performance: Node-count and search benchmarks.

## Research And Future Development

Current experimental directions include neural-network channel grafts, incremental piece-relationship evaluation, specialized tactical and positional subnetworks, improved training through large-scale teacher distillation, hardware-aware neural architecture optimization, search improvements, multi-threaded performance qualification, Syzygy integration/expanded tablebase integration, and even quantum-based search and evaluation algorithms, such as a selectively expanded move-path graph with adversarial tactical-interest potentials (unitary quantum dynamics, spectral ground state and heat diffusion are distinct arms), as well as a conditional, custom-trained Born quantum circuit architecture.

## Planned And Experimental Features

- NNUE data scaling: Improve evaluation through larger, more diverse, stronger-teacher datasets.
- Active distillation: Select informative positions using disagreement and search-budget instability.
- Counterfactual LMR prediction: Learn when reductions risk overlooking important moves.
- Search-risk gating: Dynamically regulate selective search decisions.
- Continuation history: Improve contextual move ordering.
- Correction history: Improve evaluation corrections from previous search experience.
- Root policy/reranking: Add a compact learned move-ranking model.
- SMP improvements: Improve multi-thread scaling and search coordination.
- Syzygy integration: Expand verified endgame WDL/DTZ capabilities.
- Search and time management: Improve time allocation, pruning, reductions, and search efficiency.
- Independent strength calibration: Establish defensible ratings against external engine pools.

## Experimental Research And Development

- Dynamic mobility and influence heatmaps.
- Threat-aware positional evaluation.
- Spectral graph representations of chess positions.
- Graph diffusion and resolvent-based evaluation.
- Persistent homology and topological position descriptors.
- Quantum-walk-inspired search models.
- Learned search-decision auditing.
- Chessformer-inspired policy networks.
- NNUE models trained on disagreements between strong engines.
- Mathematical methods for evaluating positional complexity and uncertainty.

## Retained Windows Release

**Retained v53** uses the v52 executable and a new folded-geometry NNUE model.
Training updated the 512-channel feature transformer. The exported model uses
ordinary NIMZOV2 feature rows and the v52 output weights. Install the executable
and adjacent network together from the [retained-v53 tag](https://github.com/sondernextdoor/engine-x/tree/retained-v53).
The [release record](verification/retained-v53.json) identifies both files by SHA-256.

On the same Windows host, both roles used one thread, 128 MiB of hash and
separate networks on the same executable. The 3+0.03 development screen
scored 81 wins, 75 draws and 44 losses against v52. On a fresh book the
logistic [0,40] SPRT reached H1 after 262 games (101 wins, 98 draws and
63 losses, LLR 4.6359, upper threshold 4.5539). The independent 10+0.1
confirmation scored 76 wins, 77 draws and 47 losses over 100 opening pairs.

The default VNNI release gate passed all 21 checks, including ASAN. In the
installed package the engine loaded the adjacent network, reproduced two
reference searches, passed eight UCI checks and matched the legal-move oracle
on 597 positions.

The retained release requires Windows x64 with AVX-512/VNNI support.
Threads defaults to 1; Hash defaults to 64 MiB, while the declared strength
matches use 128 MiB. Other thread counts, CPUs, networks, active ray models or
tablebases require their own qualified comparison.

---

## Lichess Bot (Juno-v1) And Elo Estimation

The engine (primarily without access to an opening-book/database), was registered and deployed as an official Lichess bot, where it's accumulated ~900 games, reaching and maintaining a Lichess Elo of ~2400-2500 in all three tested time-controls: bullet, blitz, and rapid. It can be viewed and played against here: https://lichess.org/@/Juno-v1 (alternatively, you can search for "Juno-v1" on Lichess directly). 

When paired against the latest release of Stockfish 19, it decisively wins in controlled, mixed-color, multi-match arenas against UCI_ELO levels 1320-3000 (consistently beating 2850 UCI_ELO Stockfish 19 with resulting records generally around ~1W/9D/0L, while when paired against 3190 UCI_ELO, it generally scores around ~0W/4D/6L), giving us a crossover/shallow-estimate of ~2900 Elo; from these two datasets, we can reasonably, *but not verifiably*, ascertain Nimzo/Juno's strength-level to be roughly ~2950 CCRL Elo; however, it's important to note that this is merely an approximation and is not a verified rating, strength-level, or performance claim (additionally, several factors were not controlled for or remedied, factors that may skew the Elo+-). Proper, proven methodological testing and verification must be thoroughly implemented before any actual strength claims can be made.

## Engine-Q Research Branch

The experimental quantum-inspired engine augmentations that have been subject to experimentation and/or research are the following:

- Sparse spectral ground-state ranking.
- Graph diffusion.
- Small continuous-time quantum walks.
- Conditional Born-machine WDL prediction.
- Quantum fidelity Born tactical-distribution model.
- PageRank.
- Model distillation.
- Proof verification.
- Hardware-noise experiments.
- PyTorch/Cirq experiments.

Engine Q implements a quantum walk graph via quantum-state evolution, where superposition and interference determine how probability amplitudes propagate. An additional architectural component is the quantum circuit born machine (QCBM), which learns a probability distribution using parameterized quantum circuits and Born-rule measurement probabilities.

*Engine Q remains a highly-experimental branch.*

## Native Hardware

- CPU: AMD Ryzen 7 7700X (8 Cores/16 Threads, Zen 4, 4.5GHz/5.4GHz).
- GPU: NVIDIA GeForce RTX 5060 (Blackwell, 8GB GDDR7 VRAM, 2.28GHz/2.54GHz, 3,840 CUDA Cores).
- RAM: Corsair 2x 16GB (32GB) 6000MHz DDR5 (Dual-Channel).
- OS: Windows 11 Home (initial), Windows 11 Pro (current/main), Linux Ubuntu Server LTS (cloud)).

## Cloud Hardware

- Dedicated VM instance: 128 vCPUs (1 x c7a.32xlarge, AMD EPYC 9R14), 256GB RAM.
- Spot Fleet/Instances: 288 vCPUs (18 × c6i.4xlarge, Intel Xeon Scalable, Ice Lake), 576GB RAM; 16 vCPUs/32GB RAM per instance.
- Dedicated VM instance: 8 CPU cores (1 x Standard_F8als_v7, AMD EPYC 9005, no SMT), 16GB RAM; this instance was previously reserved for our Lichess bot, Juno-v1 (https://lichess.org/@/Juno-v1), which was configured to run on the Windows-based machine via Wine.
- *No GPU compute or acceleration*

## Highlights & Features (Initial)

### 1. Robust Bitboard Engine & Magic Bitboards
- **Bitboard Architecture**: Board representation using 64-bit unsigned integers (`uint64_t`) for pieces, colors, and occupancy.
- **Instant Magic Initialization**: Replaced the legacy runtime brute-force magic number finder with deterministic precomputed magic structures (`magic/Include/PrecomputedMagics.hpp`). Magic bitboard initialization drops from ~280ms to **under 7ms**.
- **Accurate Attack Generation**: Fast lookup for slider attacks (Rooks, Bishops, Queens) using precomputed magic indexes and occupancy masks, combined with bit-shift lookups for Pawns, Knights, and Kings.

### 2. Complete Chess Rule Compliance & Bug Fixes
- **Board Orientation Display**: Fixed the horizontal mirroring bug where file A appeared on the right and file H on the left. The board now correctly displays Rank 8 down to 1 and File A across to H.
- **King Diagonal Wrap-Around**: Fixed king attack bitboard calculation where diagonal moves wrapped between files A and H (+7 and -7 clipping).
- **Black Pawn Attacks Wrap-Around**: Fixed black pawn captures where file clipping was inverted, allowing illegal diagonal wraparounds across the edge of the board.
- **Attack vs. Push Separation**: Corrected `get_pawn_attacks()` to only report capture squares. Forward pawn pushes are no longer treated as attacks (which previously broke king-in-check and castling-through-check detection).
- **Pawn Promotion**: Fully implemented promotion generation, execution, and undo for Queen (`q`), Rook (`r`), Bishop (`b`), and Knight (`n`).
- **En Passant**: Full en passant tracking, capture execution, square removal, and reversible unmake support.
- **Castling Verification**:
  - Corrected Black kingside and queenside castling target bitmasks.
  - Added missing B1/B8 empty-square checks for Queenside castling (C1/D1/B1 and C8/D8/B8 must all be empty).
  - Fixed rook move tracking: moving the A-file rook now revokes Queenside castling rights, and moving the H-file rook revokes Kingside castling rights.
  - Added castling rights revocation when an opponent rook on A1/H1/A8/H8 is captured.
  - Fixed `unmake_move()` to properly restore previous castling rights and en passant square.
- **Queen Attack Occupancy**: Fixed `get_queen_attacks(sq, occ)` which previously ignored the `occ` parameter.
- **Check and Pin Detection**: Robust pseudo-legal move validation and king safety verification via `is_square_attacked()`.

### 3. Search & Evaluation
- **PeSTO Tapered Piece-Square Evaluation**: Midgame and Endgame piece-square tables dynamically weighted by non-pawn material phase (0 to 24), providing smooth positional transitions from opening to endgame.
- **Negamax Alpha-Beta Pruning**: Recursive search with fail-soft alpha-beta pruning.
- **Quiescence Search**: Evaluates tactical captures until positions reach a quiet state, preventing the horizon effect.
- **Move Ordering**:
  - Transposition table best move scored first.
  - **MVV-LVA** (Most Valuable Victim - Least Valuable Attacker) for captures.
  - **Killer Move Heuristic** (2 killer moves per ply for quiet cutoffs).
  - **History Heuristic** table indexing move effectiveness.
- **Transposition Table**: 64 MB default hash table (configurable via UCI `Hash` option) with 64-bit Zobrist hashing, storing depth, score flag (Exact, Lowerbound, Upperbound), and best move.
- **Draw Detection**: Threefold repetition detection via game history stack and 50-move rule counter.
- **Iterative Deepening**: Progressively deeper searches with early time-management abort support.

### 4. Dual-Mode Interface: Interactive CLI & UCI Protocol
Nimzo can be played directly inside any terminal or loaded into any standard chess GUI:
- **UCI Protocol**: Compatible with **Arena**, **CuteChess**, **Lichess-bot**, **Fritz**, and **BanksiaGUI**. Auto-detected when launched by a GUI.
- **Interactive Terminal UI**: Beautiful ASCII chessboard with rank and file coordinates, side to move, castling rights, en passant, halfmove clocks, static evaluations, and built-in Perft test suite.

---

## Perft Benchmark Suite

All standard Perft positions have been verified against reference node counts:

| Position | Depth | Nodes | Time (O2 / x64) |
|---|---|---|---|
| **Starting Position** | 1 | 20 | < 1 ms |
| | 2 | 400 | < 1 ms |
| | 3 | 8,902 | < 1 ms |
| | 4 | 197,281 | ~6 ms |
| | 5 | 4,865,609 | ~130 ms |
| **KiwiPete** (Complex tactics/pins) | 1 | 48 | < 1 ms |
| | 2 | 2,039 | < 1 ms |
| | 3 | 97,862 | ~3 ms |
| | 4 | 4,085,603 | ~115 ms |
| **Position 3** (Endgame / Pawns) | 5 | 674,624 | ~18 ms |
| **Position 4** (Castling / Checks) | 4 | 422,333 | ~12 ms |
| **Position 5** (Promotion heavy) | 4 | 2,103,487 | ~62 ms |

---

## Building

### Option A: Using Visual Studio / MSBuild
Open developer prompt and run:
```powershell
msbuild "Nimzo C++.sln" /p:Configuration=Release /p:Platform=x64
```
The Release/x64 default is the qualified `smp-v2-vnni` profile.
Its rebuilt executable is generated at
`x64/Release/profiles/smp-v2-vnni/Nimzo C++.exe`, with its model alongside.
Use the checked-in `Nimzo.exe` and `Nimzo.nnue` pair for the exact retained product.
A rebuild needs identity reconciliation and qualification before substitution.

### Legacy Diagnostic Profile

```powershell
msbuild "Nimzo C++.sln" /p:Configuration=Release /p:Platform=x64 /p:NimzoFeatureProfile=default
```

Debug/Win32 defaults and this explicit historical profile receive the pinned
legacy network, materialized from the `retained-v50` Git tag. For a source
archive without Git, the materializer accepts an explicit pinned source file.
This alternative is not the retained NNUE v2 product. Direct `cl main.cpp`
commands omit the retained feature profile and should not be used as a release build.

---

## Usage & Commands

### Interactive Console Mode
Simply launch `Nimzo.exe` from your terminal or command prompt:
```powershell
./Nimzo.exe
```

#### Available Commands:
- `d` or `display`: Renders the board, side to move, castling rights, en passant square, and static evaluation.
- `e2e4` (or any move in UCI coordinate notation): Plays a move on the board. Promoted pieces are specified by appending the piece char: `e7e8q`.
- `undo`: Reverts the last played move.
- `new`: Resets the board to the standard starting position.
- `fen <fen_string>`: Sets the board from a custom FEN string.
- `go [depth <N>] [movetime <ms>]`: Tells Nimzo to calculate and make the best move for the current side.
- `eval`: Prints the static positional evaluation score in centipawns.
- `legal`: Displays all pseudo-legal and legal moves available in the current position.
- `perft <depth>`: Runs move path enumeration benchmark to verify move generation accuracy.
- `perftdiv <depth>`: Runs perft and breaks down node counts for each root move.
- `quit`: Exits the program.

### UCI Mode
To use Nimzo in a GUI such as **Arena** or **CuteChess**:
1. Open your GUI's Engine Manager.
2. Add a new UCI engine and point to `Nimzo.exe`.
3. Start a game or tournament against Nimzo!

Supported UCI commands: `uci`, `isready`, `setoption name Hash value <MB>`, `ucinewgame`, `position [startpos | fen <FEN>] [moves <m1> ...]`, `go [depth <D>] [movetime <ms>] [wtime <ms> btime <ms> ...]`, `stop`, and `quit`.

---

## Project Structure (Initial)

```
NimzoChessEngine/
├── magic/
│   ├── Include/
│   │   ├── AttacksGeneratorBase.hpp
│   │   ├── BishopAttacksGenerator.hpp
│   │   ├── BishopMasksGenerator.hpp
│   │   ├── BitboardOperations.hpp
│   │   ├── BitOperations.hpp
│   │   ├── FastMagicBitboards.hpp
│   │   ├── MasksGeneratorBase.hpp
│   │   ├── Permutations.hpp
│   │   ├── PrecomputedMagics.hpp      <-- Instant magic bitboard structures
│   │   ├── RookAttacksGenerator.hpp
│   │   └── RookMasksGenerator.hpp
│   └── Source/
│       ├── AttacksGeneratorBase.cpp
│       ├── BishopAttacksGenerator.cpp
│       ├── BishopMasksGenerator.cpp
│       ├── BitboardOperations.cpp
│       ├── BitOperations.cpp
│       ├── FastMagicBitboards.cpp
│       ├── MasksGeneratorBase.cpp
│       ├── Permutations.cpp
│       ├── RookAttacksGenerator.cpp
│       └── RookMasksGenerator.cpp
├── main.cpp                           <-- Core engine: search, eval, movegen, UCI & CLI
├── Nimzo C++.sln                      <-- Visual Studio Solution
├── Nimzo C++.vcxproj                  <-- MSBuild Project File
├── Nimzo.exe                          <-- Pre-compiled 64-bit Release executable
└── README.md
```

---

## Credits, License & Origins

***Humans** set direction and authorize; **Agents** execute and audit; **Evidence** adjudicates.*

## *Primarily* Human

- **Nicholas Galioto** (Engine architecture, bitboards/precomputed magic bitboards, game rules, alpha-beta search, basic move evaluation, and other features; creating the first iteration - *Nimzo 1.0, 2022 build*).
- **Nicholas Galioto** (Lead engineer/developer, DevOps engineer and orchestrator, researcher, lead architectural director and orchestrator of non-human agents and tooling).
- **Ronald Friederich** (Evaluation tables adapted from PeSTO's Piece-Square Tables).

## *Primarily* Non-Human (AI, infrastructure, and compute)

- **Various AI Models:** (General engineering; improved precomputed magic bitboards, rule fixes, evaluation, search, UCI implementation and other features; creating the second iteration - *Nimzo 2.0 (Juno), 2026 build*).

- **OpenAI:** (*AI Models*: GPT 6 Astra, GPT 6.1 Sol, GPT 6 Luna; *Infrastructure/Software*: Codex, ChatGPT). 
  
  - Primary/Senior Engineering.
  - Primary/High-Level Research and Development.
  - High-Level Analysis.
  - High-Level Refactoring.
  - High-Level DevOps.
  - Lead AI.

- **Google:** (*AI Models*: Gemini 4 Argon, Gemini 4 Hydrogen, Gemini 3.8 Flash, Gemini 3.1 Pro). 
  
  - Mid-Level Engineering.
  - Secondary/High-Level Research and Development.
  - Mid-Level DevOps.

- **Alibaba:** (*AI Models*: Qwen 3.8 Max; *Infrastructure/Software*: Alibaba Cloud/AI Models, Qwen Code). 
  
  - Junior Engineering.

- **Z.ai:** (*AI Models*: GLM-5.3, GLM-5.3-Flash). 
  
  - Mid-Level Engineering.
  - Mid-Level Debugging Agent.
  - Junior Research and Development.
  - Junior DevOps.

- **DeepSeek:** (*AI Models*: DeepSeek V4.1 Flash 1017, DeepSeek V4.1 Flash; *Infrastructure/Software*: DeepSeek Harness). 
  
  - Fast Mid-Level Engineering.
  - Batch Work.

- **Moonshot AI:** (*AI Models*: Kimi K3.1 Pro, Kimi K3). 
  
  - Mid-Level Engineering.
  - Mid-Level Analysis.
  - Junior Debugging Agent.

- **StepFun:** (*AI Models*: Step 5 Preview). 
  
  - Junior Engineering.
  - Mid-Level Codebase Analysis.

- **Anthropic:** (*AI Models*: Claude Opus 5.5, Claude Fable 5.1, Claude Sonnet 5.5). 
  
  - High-Level Research and Development.
  - High-Level Engineering (Minimal).

- **NVIDIA:** (*AI Models*: Nemotron 3.5 Super VL, Nemotron 3 Ultra; *Infrastructure/Software*: NIM). 
  
  - Junior Engineering.
  - Mid-Level Research and Development.
  - Batch Work.

- **Meta:** (*AI Models*: Muse Wonder Full). 
  
  - High-Level Research.
  - High-Level General Analysis (Code, Concepts).

- **MiniMax AI:** (*AI Models*: MiniMax M3.1 Flash). 
  
  - Junior Engineering.
  - Mid-Level Research and Development.

- **Anomaly:** (*Infrastructure/Software*: OpenCode). 
  
  - Agentic Harness.

- **Bohdan Triapitsyn:** (*Infrastructure/Software*: OpenChamber). 
  
  - Secondary Agentic Development Platform (behind Codex).

- **Linux Foundation/Agentic AI Foundation:** (*Infrastructure/Software*: Goose). 
  
  - Minor Agentic Harness.

- **Amazon:** (*Infrastructure/Software*: AWS, Bedrock/AI Models, Various Cloud Services, etc.). 
  
  - Main Cloud Provider.

- **Microsoft:** (*Infrastructure/Software*: Azure, Foundry/AI Models, Various Cloud Services, etc.). 
  
  - Secondary Cloud Provider.

- **Poe:** (*Infrastructure/Software*: Brief AI Model Prompting).
  
  - High-Level Research and Analysis.
