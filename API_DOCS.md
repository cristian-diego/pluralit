# API Documentation — Document Processing System

**Base URL**: `http://localhost:5000` (Docker) or `https://localhost:5001` (local)

**Interactive Docs**: Swagger UI available at `/swagger`

---

## Endpoints

### POST /process/start

Start a new document analysis process.

**Request Body**:
```json
{
  "folder_path": "./data",
  "batch_size": 5
}
```

| Field | Type | Required | Default | Description |
|---|---|---|---|---|
| `folder_path` | string | Yes | — | Path to folder containing .txt files |
| `batch_size` | int | No | 5 | Number of files to process per batch |

**Response** `202 Accepted`:
```json
{
  "process_id": "a1b2c3d4-e5f6-7890-abcd-ef1234567890",
  "status": "RUNNING",
  "progress": {
    "total_files": 10,
    "processed_files": 0,
    "percentage": 0
  },
  "started_at": "2024-01-15T10:30:00Z",
  "estimated_completion": null,
  "results": null
}
```

**Errors**:
- `400 Bad Request` — Folder does not exist or contains no .txt files

---

### POST /process/stop/{process_id}

Stop a running or paused process.

**Response** `200 OK`:
```json
{
  "process_id": "...",
  "status": "STOPPED",
  ...
}
```

**Errors**:
- `404 Not Found` — Process ID does not exist
- `409 Conflict` — Process is in a terminal state (COMPLETED, FAILED, STOPPED)

---

### POST /process/pause/{process_id}

Pause a running process. Processing stops between batches and resumes when `/resume` is called.

**Response** `200 OK`:
```json
{
  "process_id": "...",
  "status": "PAUSED",
  ...
}
```

**Errors**:
- `404 Not Found` — Process ID does not exist
- `409 Conflict` — Process is not in RUNNING state

---

### POST /process/resume/{process_id}

Resume a paused process.

**Response** `200 OK`:
```json
{
  "process_id": "...",
  "status": "RUNNING",
  ...
}
```

**Errors**:
- `404 Not Found` — Process ID does not exist
- `409 Conflict` — Process is not in PAUSED state

---

### GET /process/status/{process_id}

Query the current status and progress of a process.

**Response** `200 OK`:
```json
{
  "process_id": "a1b2c3d4-e5f6-7890-abcd-ef1234567890",
  "status": "RUNNING",
  "progress": {
    "total_files": 10,
    "processed_files": 3,
    "percentage": 30.0
  },
  "started_at": "2024-01-15T10:30:00Z",
  "estimated_completion": null,
  "results": {
    "total_words": 2450,
    "total_lines": 120,
    "total_characters": 15800,
    "most_frequent_words": ["the", "of", "and", "to", "a", "in", "that", "is", "for", "it"],
    "files_processed": ["doc1.txt", "doc2.txt", "doc3.txt"]
  }
}
```

**Errors**:
- `404 Not Found` — Process ID does not exist

---

### GET /process/list

List all processes and their current states.

**Response** `200 OK`:
```json
[
  {
    "process_id": "...",
    "status": "COMPLETED",
    "progress": { "total_files": 10, "processed_files": 10, "percentage": 100.0 },
    ...
  },
  {
    "process_id": "...",
    "status": "RUNNING",
    "progress": { "total_files": 5, "processed_files": 2, "percentage": 40.0 },
    ...
  }
]
```

---

### GET /process/results/{process_id}

Get the full analysis results for a completed process.

**Response** `200 OK`:
```json
{
  "process_id": "a1b2c3d4-e5f6-7890-abcd-ef1234567890",
  "status": "COMPLETED",
  "progress": {
    "total_files": 10,
    "processed_files": 10,
    "percentage": 100.0
  },
  "started_at": "2024-01-15T10:30:00Z",
  "estimated_completion": "2024-01-15T10:30:05Z",
  "results": {
    "total_words": 9500,
    "total_lines": 450,
    "total_characters": 62000,
    "most_frequent_words": ["the", "of", "and", "to", "a", "in", "that", "is", "for", "it"],
    "files_processed": ["doc1.txt", "doc2.txt", "doc3.txt", "doc4.txt", "doc5.txt", "doc6.txt", "doc7.txt", "doc8.txt", "doc9.txt", "doc10.txt"]
  }
}
```

**Errors**:
- `404 Not Found` — Process ID does not exist
- `409 Conflict` — Process has not completed yet

---

## Process States

| State | Description |
|---|---|
| `PENDING` | Process created but not yet started |
| `RUNNING` | Processing files in progress |
| `PAUSED` | Process temporarily paused between batches |
| `COMPLETED` | All files processed successfully |
| `FAILED` | Process terminated due to an error |
| `STOPPED` | Process manually stopped by user |

### Valid State Transitions

```
PENDING  → RUNNING, STOPPED
RUNNING  → PAUSED, COMPLETED, FAILED, STOPPED
PAUSED   → RUNNING (resume), STOPPED
COMPLETED, FAILED, STOPPED → (terminal, no transitions)
```

---

## Error Format

All errors follow [RFC 7807 Problem Details](https://www.rfc-editor.org/rfc/rfc7807):

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.5",
  "title": "Not Found",
  "status": 404,
  "detail": "Process a1b2c3d4-e5f6-7890-abcd-ef1234567890 not found.",
  "instance": "/process/status/a1b2c3d4-e5f6-7890-abcd-ef1234567890"
}
```

| HTTP Code | When |
|---|---|
| `400` | Invalid folder path, no .txt files found |
| `404` | Process ID does not exist |
| `409` | Invalid state transition (e.g., stop completed process, get results before completion) |
| `500` | Unexpected server error |
