<p align="center">
  <img src="docs/logo/pronoia-wordmark.svg" alt="Pronoia — Foresight where the fear used to be." width="620"/>
</p>

<p align="center">
  <img src="https://img.shields.io/badge/.NET-10-512BD4" alt=".NET 10"/>
  <img src="https://img.shields.io/badge/Azure%20AI%20Foundry-Mistral--small-0078D4" alt="Azure AI Foundry"/>
  <img src="https://img.shields.io/badge/Foundry%20IQ-Azure%20AI%20Search-1b9e9e" alt="Foundry IQ via Azure AI Search"/>
  <img src="https://img.shields.io/badge/MCP-5%20tools-1b263b" alt="Model Context Protocol"/>
  <img src="https://img.shields.io/badge/Human--in--the--Loop-approval%20queue-f4a259" alt="Human in the loop"/>
</p>

Pronoia is a predictive-maintenance AI agent for industrial equipment. It watches sensor data from an IoT fleet, reasons about the **trend** (not a single threshold), and — in two explicit reasoning steps — diagnoses the fault and prescribes the action a human operator should take, **before the machine fails**.

Built for the [Agents League Hackathon](https://developer.microsoft.com/en-us/reactor/series/S-1658/) — **Track: Reasoning Agents** — using Azure AI Foundry.

> The name is the Greek opposite of *paranoia* — forethought, providence, seeing ahead instead of spiralling.

---

## Hackathon compliance map

| Requirement | Where Pronoia meets it |
|-------------|------------------------|
| **Microsoft IQ layer** (mandatory) | **Foundry IQ** — Azure AI Search knowledge index (`pronoia-maintenance-kb`). `FoundryIqGroundingService` retrieves cited maintenance procedures before the agents reason — `src/Pronoia.Agent/FoundryIq/` |
| **Reasoning Agents track** — multi-step reasoning | Two-agent pipeline: Diagnostician (Hop 1 — diagnose) → Maintenance Planner (Hop 2 — prescribe), separate tool surfaces, auditable chain — `src/Pronoia.Agent/MultiAgent/` |
| **Microsoft Foundry** as the track tool | Azure AI Foundry (`pronoiafoundry`, East US), Mistral-small deployment |
| **Public GitHub repo + README** | This repo |
| **Demo video** | [youtu.be/Qn5FaqX1sT8](https://youtu.be/Qn5FaqX1sT8) — 1:10, both agents + the human gate in action |
| **Reliability & safety** | Least-privilege tool surfaces + human approval queue — see [Safety by design](#safety-by-design) |

---

## The 20-year arc

This is not a new idea. It is the same instinct, rebuilt as the tools caught up:

| Year | Artifact | Decision logic |
|------|----------|----------------|
| 2005 | College seminar — *Packet Sniffing* | Passive monitoring — spot the anomaly |
| 2006 | BTech project — *PIC Based Factory Automation & Monitoring* (first program, PIC 16F73, assembly) | Threshold control of a chemical plant |
| 2015 | MTech — *Real-Time Data Collection on BeagleBone* ([ACM WCI '15](https://dl.acm.org/doi/10.1145/2791405.2791408)) | Threshold + push alert |
| 2026 | **Pronoia** | **AI reasoning over the trend** |

Watch the flow, find the pattern, respond before it fails. The only thing that changed in twenty years is *what does the deciding* — hardcoded comparison → threshold → reasoning.

---

## How it works

### Two-agent reasoning pipeline

```
┌─ Agent 1: DIAGNOSTICIAN ──────────────────────────────┐
│  list_machines                                        │
│      ↓                                                │
│  get_current_readings   ← change-detector verdict     │
│      ↓                    (Normal / Drift / Breach)   │
│  get_sensor_history     ← trend data                  │
│      ↓                                                │
│  flag_for_review        ← Hop 1: what is wrong & why  │
└──────────────┬────────────────────────────────────────┘
               │  diagnosis + severity
               ↓
┌─ Agent 2: MAINTENANCE PLANNER ────────────────────────┐
│  + Foundry IQ grounded procedures (cited)             │
│      ↓                                                │
│  recommend_action       ← Hop 2: what the operator    │
│                           should do, and how urgently │
└───────────────────────────────────────────────────────┘
```

**Agent 1 — Diagnostician:** reads sensor history, identifies the fault, assesses severity, and calls `flag_for_review` with full reasoning. Its tool surface is read-heavy — it can observe and flag, not prescribe.

**Agent 2 — Maintenance Planner:** receives the diagnosis plus maintenance procedures retrieved through Foundry IQ, and calls `recommend_action` with a cited action and urgency. Its tool surface is exactly one tool — it cannot re-diagnose. When nothing is flagged, the Planner doesn't run at all.

The hops are separate agents with separate tool surfaces — not inferred from prose. Judges and operators can see exactly where the reasoning changed register. The tool surface per agent *is* the role boundary.

The original single-agent pipeline remains in the codebase — `"Provider": "AzureFoundry"` instead of `"AzureFoundryMultiAgent"`. One config value switches pipelines.

### The cheap pre-filter

An LLM call on every sensor tick would be wasteful and slow. A deterministic .NET change-detector runs first:

- **Breach** — recent average outside normal range
- **Drift** — recent average sustained ≥15% above baseline, *still inside* the range (the predictive catch)
- **Normal** — near baseline

The agent only runs when the detector says something is worth a closer look. This mirrors the architecture from the 2015 PRUSS paper — the threshold layer kept, the reasoning layer added on top.

### MCP tool surface

Five tools. Deliberately minimal — four reads and one flag write. The absence of shutdown, acknowledge, and set-threshold tools is the guardrail: the agent can observe and recommend; it cannot act on equipment.

| Tool | What it does |
|------|-------------|
| `list_machines` | All machines + sensor configs + normal ranges |
| `get_current_readings` | Latest reading per sensor + change-detector verdict |
| `get_sensor_history` | Recent N readings for one sensor, newest first |
| `flag_for_review` | Writes a fault entry to the review queue (Hop 1) |
| `recommend_action` | Records the prescribed maintenance action + urgency (Hop 2) |

### Safety by design

Safety here is not a filter bolted on after the fact — it is the architecture:

- **The agents cannot act on equipment.** There is no shutdown, acknowledge, or set-threshold tool to misuse. The strongest thing any agent can do is write a recommendation to a queue.
- **Least privilege per agent.** The Diagnostician can read sensors and flag — it cannot prescribe. The Maintenance Planner has exactly one tool — it cannot re-diagnose or read raw data it wasn't given.
- **No prescription without a diagnosis.** The Planner only runs when the Diagnostician flagged something. A healthy machine never generates a maintenance action.
- **Human in the loop, always.** Every diagnosis and recommendation lands in the approval queue. The operator approves or rejects in the dashboard — the agent never closes its own loop.
- **Grounded, cited prescriptions.** Foundry IQ injects verified maintenance procedures with source citations, so the Planner prescribes from documented procedure rather than pure inference.
- **Deterministic pre-filter.** The LLM only wakes when the change-detector finds drift or breach — no AI in the hot path on healthy data, fewer chances to hallucinate, lower cost.

---

## Demo output

Bearing-wear scenario — vibration drifting +58% above baseline:

```
Machine:              PUMP-01
Severity:             Drift
Flagged:              True
Timestamp:            2026-06-09T05:12:44.7521078+00:00

--- Step 1: Diagnosis ---
The vibration sensor on PUMP-01 is showing a sustained drift with a recent average
of 3.39 mm/s, which is 61.2% above the baseline of 2.1 mm/s. The latest reading is
3.081 mm/s, and the vibration readings have been consistently high over the past 20
readings, with several values exceeding 3.5 mm/s. This sustained drift indicates a
developing fault that warrants attention.

Predicted Trajectory:
I recommend scheduling a bearing inspection within 48 hours.

--- Step 2: Recommended Action ---
Action:   Schedule bearing inspection — vibration trending toward breach within 48 hours at current rate
Urgency:  Within48h
```

Breach scenario — temperature + vibration both outside normal range:

```
Machine:              PUMP-01
Severity:             Breach
Flagged:              True

--- Step 1: Diagnosis ---
The temperature sensor shows a sustained high trend above the normal maximum,
indicating potential overheating. The vibration sensor shows an increasing trend,
suggesting potential mechanical issues such as bearing wear or misalignment.

--- Step 2: Recommended Action ---
Action:   Inspect cooling system and check for overheating causes. Inspect bearings
          and alignment for potential mechanical issues.
Urgency:  Immediate
```

---

## Architecture

```mermaid
flowchart LR
    SIM[Simulator<br/>sensor stream + fault scenarios] --> DB[(SQLite<br/>readings)]
    DB --> MCP[MCP Server<br/>5 tools, stdio]
    DET[Change Detector<br/>Normal / Drift / Breach] --> MCP
    MCP <-->|tool calls| AGENT[Reasoning Agent<br/>Azure AI Foundry · Mistral-small]
    IQ[(Foundry IQ<br/>Azure AI Search KB)] -->|cited grounded context| AGENT
    AGENT -->|"Hop 1: flag_for_review<br/>Hop 2: recommend_action"| QUEUE[(Review Queue)]
    QUEUE --> DASH[Blazor Dashboard<br/>human approve / reject]
```

```
src/
  Pronoia.Core/        Domain models (Reading, SensorType) + fleet/scenario config
  Pronoia.Data/        SQLite store — IReadingStore (readings) + IReviewStore (review queue + action recommendations)
  Pronoia.Simulator/   BackgroundService — baseline stream + scenario drift → SQLite
  Pronoia.Detection/   Change-detector pre-filter: Breach + in-range Drift
  Pronoia.Mcp/         MCP server — 5 tools, stdio transport (ModelContextProtocol v1.3.0)
  Pronoia.Agent/       Reasoning agent — IReasoningAgent interface, Claude + Azure Foundry backends, McpClientWrapper
  Pronoia.Runner/      Console host — wires DI, runs diagnosis, prints two-hop output
  Pronoia.Dashboard/   Blazor Server dashboard — live sensor feed + human approval queue
tests/
  Pronoia.Tests/       xUnit — evaluator unit tests + detector integration tests (7 green)
```

### Provider-agnostic by design

```csharp
// appsettings.json
{ "ReasoningAgent": { "Provider": "AzureFoundry" } }  // or "Claude"
```

One interface (`IReasoningAgent`), two implementations. Switching provider is a config change — no code change. Adding a third (Ollama, OpenAI) is a new class.

---

## Stack

- **.NET 10** — current LTS
- **Azure AI Foundry** (`pronoiafoundry`, East US) — Mistral-small deployment via OpenAI SDK with custom endpoint
- **Foundry IQ / Azure AI Search** — knowledge retrieval layer; grounds agent prescriptions in cited maintenance procedures
- **Model Context Protocol** v1.4.0 — stdio transport, 5 tools
- **Microsoft.Data.Sqlite** — lean high-frequency write path (not EF Core)
- **xUnit** — unit + integration tests
- **Anthropic SDK** 5.10.0 — alternate provider (Claude)

---

## How to run

### Prerequisites

- .NET 10 SDK
- Azure AI Foundry resource with a deployed model (Mistral-small recommended — GPT-4o/mini requires quota increase; Phi-4 has tool-calling limitations)
- API key set via user secrets:

```bash
dotnet user-secrets set "ReasoningAgent:AzureFoundry:ApiKey" "<your-key>" --project src/Pronoia.Runner
```

### Terminal 1 — start the simulator

```bash
# Healthy baseline (no fault)
dotnet run --project src/Pronoia.Simulator

# Inject bearing-wear scenario
dotnet run --project src/Pronoia.Simulator -- --scenario bearing-wear --db "C:\full\path\to\src\Pronoia.Mcp\pronoia.db"
```

Let it run for ~30 seconds to build up trend data.

### Terminal 2 — run the agent

```bash
# Single machine
dotnet run --project src/Pronoia.Runner -- PUMP-01

# Whole fleet — every machine in fleet.json, in sequence
dotnet run --project src/Pronoia.Runner -- --all
```

### One-time: seed the Foundry IQ knowledge base

```bash
dotnet user-secrets set "ReasoningAgent:FoundryIq:SearchEndpoint" "<azure-search-endpoint>" --project src/Pronoia.Runner
dotnet user-secrets set "ReasoningAgent:FoundryIq:ApiKey" "<azure-search-key>" --project src/Pronoia.Runner
dotnet run --project src/Pronoia.Runner -- --seed-kb
```

Without these secrets the agents still run — just ungrounded (no cited procedures).

### Terminal 3 — open the dashboard

```bash
dotnet run --project src/Pronoia.Dashboard
# → http://localhost:5221
```

The dashboard shows the live sensor feed (auto-refreshes every 3 seconds) and the human approval queue — flagged machines with the agent's diagnosis, recommended action, and Approve/Reject controls.

Configure the db and fleet paths in `src/Pronoia.Dashboard/appsettings.json` to point to the same `pronoia.db` the simulator is writing to.

### Run tests

```bash
dotnet test
```

---

## Status

- [x] Phase 1 — Architecture designed end-to-end
- [x] Phase 2 — Sensor simulator (baseline stream → SQLite)
- [x] Phase 2b — Scenario drift overlay (bearing-wear, cooling-loss)
- [x] Phase 3a — Change-detector (Breach + in-range Drift) + 7 tests green
- [x] Phase 3b — MCP server (5 tools, stdio transport)
- [x] Phase 4 — Reasoning agent — Azure AI Foundry + Claude, two-hop chain, end-to-end verified
- [x] Phase 5 — Blazor dashboard — live sensor feed + human approval queue (approve/reject + notes)
- [x] Phase 6 — Multi-agent pipeline — Diagnostician + Maintenance Planner, live-verified (drift / healthy-skip / breach)
- [x] Phase 7 — Fleet expansion — 3 machines, 4 fault scenarios, `--all` mode
- [x] Phase 8 — Foundry IQ — Azure AI Search grounding with cited maintenance procedures

---

## Notes on Azure AI Foundry model selection

| Model | Result |
|-------|--------|
| GPT-4o / GPT-4o-mini | Quota error — new Pay-as-you-go has 0 TPM default |
| Phi-4 (GlobalStandard) | Tool calling fails — vLLM `--enable-auto-tool-choice` not enabled server-side |
| **Mistral-small** | **Works** — native tool calling support |

`AzureFoundryReasoningAgent` uses the standard `OpenAI` SDK with a custom endpoint (`OpenAIClientOptions.Endpoint`) — not `Azure.AI.OpenAI`. Azure AI Foundry serverless endpoints are OpenAI-compatible but use a different URL format that `AzureOpenAIClient` does not support.

---

<p align="center">
  <img src="docs/logo/pronoia-logo.svg" width="72" alt="Pronoia"/>
  &nbsp;&nbsp;&nbsp;&nbsp;
  <img src="docs/logo/mathesis-logo.svg" width="72" alt="Mathesis"/>
</p>
<p align="center"><i>Pronoia watches machines. Mathesis grows people.<br/>
Same engine, same conviction: AI should reason, cite, and recommend — humans act.</i></p>

## Design decisions

- **Deterministic detection, LLM reasoning.** Sensor anomaly detection is conventional code — thresholds and signal logic that are testable and repeatable. The LLM enters only where it adds value: causal reasoning over the anomaly and explaining it to a human. AI is not used where determinism is cheaper and safer.
- **Human-in-the-loop by design.** The pipeline ends in a notification and a recommendation, never an autonomous action on the fleet. Twenty years of building monitoring systems (PIC factory sensors → PRUSS/ACM paper → this) converge on the same shape: sense the anomaly, reason about it, notify a human.
- **Two-agent split over one omniscient agent.** Separating analysis from reasoning keeps each prompt small, testable, and independently improvable — the same argument as single-responsibility in code.
