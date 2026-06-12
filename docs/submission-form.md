# Pronoia — Hackathon Submission Content

*Agents League Hackathon · Track: Reasoning Agents · June 2026*

---

## Project Name
Pronoia

## Tagline
An AI reasoning agent that diagnoses industrial faults and prescribes maintenance actions — before the machine fails.

## Description (short, ~150 words)

Pronoia is a predictive-maintenance multi-agent system built on Azure AI Foundry. It monitors IoT sensor data from an industrial fleet, uses a deterministic change-detector as a cheap pre-filter, then wakes a two-agent reasoning team:

**Agent 1 — Diagnostician:** queries sensor history via MCP tools, identifies the developing fault, and calls `flag_for_review` with full reasoning. Its tool surface is read-heavy — it can observe and flag, not prescribe.

**Agent 2 — Maintenance Planner:** receives the diagnosis plus maintenance procedures retrieved through Foundry IQ (Azure AI Search), and calls `recommend_action` with a specific, cited action and urgency level (Immediate / Within24h / Within48h / Monitor). Its tool surface is exactly one tool.

The hops are separate agents with separate tool surfaces — not inferred from prose — making the reasoning chain auditable and explainable.

Built on .NET 10, Azure AI Foundry (Mistral-small), Foundry IQ (Azure AI Search grounding), and Model Context Protocol. Provider-agnostic by design — switching pipelines or providers is a config change.

---

## What it does

Pronoia solves a real industrial problem: machines don't fail without warning — they warn through data patterns that human operators miss because they're watching thresholds, not trends.

The system:
1. Streams realistic sensor readings (temperature, vibration, current) for a three-machine fleet (pump, compressor, motor) into SQLite via a configurable simulator
2. Runs a .NET change-detector that catches **in-range drift** — the sensor is still within safe limits but trending toward breach (the predictive catch)
3. When drift or breach is detected, wakes the two-agent reasoning team via MCP
4. The **Diagnostician** diagnoses the fault from sensor trends; the **Maintenance Planner** prescribes the action, grounded in maintenance procedures retrieved through Foundry IQ (Azure AI Search) with source citations
5. Both the diagnosis and the recommended action are persisted to a review queue for human approval

The human always has the final say. The agent can observe and recommend; it cannot act on equipment. The guardrail is the tool surface — there is no shutdown, acknowledge, or set-threshold tool.

---

## How I built it

**.NET 10 solution** with six projects:

- `Pronoia.Core` — domain models, fleet config
- `Pronoia.Data` — SQLite store (Microsoft.Data.Sqlite — lean for high-frequency writes)
- `Pronoia.Simulator` — BackgroundService generating Gaussian-jittered sensor readings + scenario drift overlays
- `Pronoia.Detection` — deterministic change-detector (Breach + in-range Drift)
- `Pronoia.Mcp` — MCP server with 5 tools via ModelContextProtocol v1.3.0
- `Pronoia.Agent` — `IReasoningAgent` interface with Azure AI Foundry and Claude backends
- `Pronoia.Runner` — console host, DI wiring, output

**Azure AI Foundry:** `pronoiafoundry` resource (East US), Mistral-small deployment. Uses the standard OpenAI SDK with a custom endpoint — Azure AI Foundry serverless endpoints are OpenAI-compatible but require `OpenAIClientOptions.Endpoint` rather than `AzureOpenAIClient`.

**Multi-agent pipeline:** two agents share one MCP session and one LLM loop, but each gets only its own subset of the MCP tools — the tool surface *is* the role boundary. The Diagnostician can read sensors and flag; it cannot prescribe. The Maintenance Planner has exactly one tool, `recommend_action`; it cannot re-diagnose. An orchestrator runs them in sequence and skips the Planner entirely when nothing is flagged. The previous single-agent pipeline remains in the codebase — switching between them is one config value.

**Foundry IQ grounding:** before the agents reason, a grounding service queries an Azure AI Search index of maintenance procedures (bearing wear, cooling loss, vibration analysis, thermal limits, motor electrical, compressor seals) using the machine type and the sensors the change-detector flagged. The retrieved procedures are injected as a cited context block — symptom signatures aid the Diagnostician, urgency guides aid the Planner, and the prescription cites its source document.

---

## Challenges

**Azure AI Foundry model selection:**
- GPT-4o and GPT-4o-mini: quota error — new Pay-as-you-go accounts have 0 TPM by default
- Phi-4: tool calling fails — `--enable-auto-tool-choice` vLLM flag not enabled server-side
- **Mistral-small: works** — native tool calling support, different backend

**Mistral plain-text tool calls:**
Mistral-small occasionally emits tool calls as plain JSON text in the message content instead of using the proper `ToolCalls` finish reason. Built a `TryExtractPlainTextToolCall` fallback that detects the pattern, parses the args, and suppresses the raw JSON from appearing in the diagnosis output.

**Shared database between simulator and MCP server:**
Two separate processes writing and reading the same SQLite file — resolved with a `--db` CLI flag on the simulator and a semaphore-guarded single connection in `SqliteReadingStore`.

---

## Accomplishments

- End-to-end verified: bearing-wear scenario → Vibration +62% above baseline → Diagnostician flags Drift → Planner prescribes with urgency — fully working
- Multi-agent pipeline live-verified across three paths: developing drift (both hops), healthy machine (Planner correctly skips), and breach escalation
- Blazor Server dashboard: live sensor feed + human approval queue (approve / reject + notes) — the human always has the final say
- Three-machine fleet (centrifugal pump, air compressor, electric motor) with four fault scenarios, analysed in one run via `--all` — adding a machine is a config edit, not code
- Foundry IQ knowledge layer: six maintenance procedure documents indexed in Azure AI Search, retrieved per-fault and cited in the agent's prescription
- Provider-agnostic architecture: Azure Foundry and Claude both work from the same codebase, config-switched
- The 20-year arc compiled: the same sense → detect → alert pattern from a 2006 PIC assembly program and a 2015 published ACM paper, now with AI reasoning on top
- 7 tests green across unit and integration layers

---

## What I learned

- Azure AI Foundry model selection matters more than expected — quota limits and vLLM flags are real blockers that documentation undersells
- Mistral-small's tool calling is reliable but not perfectly spec-compliant — defensive parsing is necessary
- MCP as an agentic tool layer is clean and powerful; the tool surface itself is an effective guardrail when designed with least-privilege intent
- Two-hop reasoning (Diagnose then Prescribe) is a more natural fit for maintenance workflows than a single-pass diagnosis — the operator needs to know *what to do*, not just *what is wrong*

---

## What's next

- Reject feedback loop: rejected recommendations become training signal for improving the agent's urgency calibration — closing the human-in-the-loop loop
- Consistency evaluation harness: run each scenario N times and report agreement on severity/urgency
- Scenario library: more fault patterns (cavitation, belt slip, filter clogging)
- Streaming agent output: watch the Diagnostician and Planner think in real time
- Growing the Foundry IQ knowledge base from real maintenance manuals

---

## Tech stack

- .NET 10
- Azure AI Foundry — Mistral-small (East US)
- Foundry IQ — Azure AI Search (Azure.Search.Documents 11.6.0)
- Model Context Protocol (ModelContextProtocol v1.4.0)
- OpenAI SDK (custom endpoint for Azure Foundry)
- Blazor Server (dashboard)
- Microsoft.Data.Sqlite
- xUnit
- Anthropic SDK 5.10.0 (alternate provider)
