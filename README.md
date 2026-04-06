# Pluralit — Document Processing System

A REST API for asynchronous document processing and text analysis, built with .NET 8 and ASP.NET Core Minimal APIs.

## Approach and Design Decisions

### Architecture

The system follows a **layered architecture** with clear separation of concerns:

- **Endpoints** (thin HTTP layer) — route mapping, request validation, HTTP status codes
- **Services** (business logic) — `ProcessManager` orchestrates state transitions, `DocumentAnalyzer` performs text analysis
- **Data** (persistence) — `ProcessRepository` abstracts EF Core + SQLite operations

### Key Technical Decisions

| Decision | Why |
|---|---|
| **ASP.NET Core Minimal API** | Less ceremony than controllers, native async, built-in OpenAPI |
| **BackgroundService + Channel\<T\>** | Producer-consumer pattern for real async processing — API writes to channel, worker consumes |
| **CancellationToken** | Native .NET mechanism for stop — no custom flags, integrates with framework |
| **ManualResetEventSlim** | Lightweight pause/resume — blocks worker thread between batches |
| **SQLite + EF Core** | Zero-config persistence with ACID guarantees, WAL mode for concurrent reads |
| **StreamReader line-by-line** | Memory-efficient — processes 100MB files without loading them entirely |
| **State Machine pattern** | Explicit valid transitions prevent illegal state changes (e.g., COMPLETED → RUNNING) |
| **Serilog structured logging** | JSON-structured logs with context (process ID, file counts) for observability |

### Concurrency Model

```
HTTP Request → ProcessManager → Channel<ProcessWorkItem> → DocumentProcessingWorker
                                    (producer)                    (consumer)
```

Each process gets:
- A `CancellationTokenSource` for stop (linked with app shutdown token)
- A `ManualResetEventSlim` for pause/resume
- Both stored in `ProcessConcurrencyState` (thread-safe `ConcurrentDictionary`)

The worker runs each process in a `Task.Run`, checking pause handles between batches.

### State Machine

```
PENDING → RUNNING → COMPLETED
  │          │ ↑
  │          │ └─ PAUSED
  │          ├─→ FAILED
  │          └─→ STOPPED
  └─→ STOPPED
```

## Installation and Usage

### Prerequisites

- .NET 8 SDK or later
- (Optional) Docker

### Running Locally

```bash
# Clone and build
git clone <repo-url>
cd pluralit
dotnet build

# Run the API
dotnet run --project src/Pluralit.Api

# API available at https://localhost:5001
# Swagger UI at https://localhost:5001/swagger
```

### Running with Docker

```bash
docker-compose up --build

# API available at http://localhost:5000
# Swagger UI at http://localhost:5000/swagger
```

### Quick Test

```bash
# Start a process analyzing the sample data
curl -X POST http://localhost:5000/process/start \
  -H "Content-Type: application/json" \
  -d '{"folder_path": "./data"}'

# Check status (replace with your process_id)
curl http://localhost:5000/process/status/{process_id}

# List all processes
curl http://localhost:5000/process/list

# Get results (after COMPLETED)
curl http://localhost:5000/process/results/{process_id}

# Stop a running process
curl -X POST http://localhost:5000/process/stop/{process_id}

# Pause/Resume
curl -X POST http://localhost:5000/process/pause/{process_id}
curl -X POST http://localhost:5000/process/resume/{process_id}
```

## Running Tests

```bash
# All tests
dotnet test

# Unit tests only (fast — ~50ms)
dotnet test tests/Pluralit.UnitTests/

# Integration tests (API lifecycle — ~1s)
dotnet test tests/Pluralit.IntegrationTests/

# Stress tests (large files + concurrency — ~10s)
dotnet test tests/Pluralit.StressTests/
```

### Test Coverage

| Suite | Tests | What It Covers |
|---|---|---|
| **Unit** | 22 | DocumentAnalyzer word/line/char counting, frequencies, encoding, cancellation; ProcessManager state transitions, validation |
| **Integration** | 8 | Full API lifecycle via WebApplicationFactory: start→poll→complete→results, stop, error codes (400/404/409) |
| **Stress** | 7 | 10MB/50MB/100MB file analysis (memory + throughput), 10 concurrent processes, rapid start/stop, high-throughput polling |

## Key Findings and Technical Considerations

1. **SQLite under concurrency**: SQLite's write lock can cause "database is locked" errors under concurrent access. Solved with retry logic (`SaveWithRetryAsync`) and WAL journal mode.

2. **Streaming vs. buffered reading**: Using `StreamReader.ReadLineAsync` instead of `File.ReadAllText` keeps memory usage flat regardless of file size — critical for 100MB+ files.

3. **Channel\<T\> backpressure**: Using unbounded channel since process starts are user-initiated (bounded by API request rate). For a production system, bounded channel with backpressure would be preferred.

4. **EF Core DbContext lifetime**: `BackgroundService` is singleton, but `DbContext` must be scoped. Solved using `IServiceScopeFactory` to create fresh scopes per work item.

## AI Usage Declaration

This project was developed with assistance from **Claude (Anthropic)** via Claude Code CLI. The AI was used for:

- Architecture design and technical decision-making
- Code generation for all source files
- Test case design and implementation
- Documentation writing

All code was reviewed and validated through compilation and test execution. The complete conversation history is available in the development environment.
