# Pronoia — Demo Script

*Step-by-step guide for presenting Pronoia to judges or an audience.*

---

## Before you start

- Simulator running with bearing-wear scenario (Terminal 1)
- Let it run ~30–60 seconds before running the agent
- Have the README open for reference
- **Pre-flight (T-20 min): run one FULL grounded analysis end-to-end** — confirm the
  `[Foundry IQ] grounded` startup line and a citation in the action text. A passing
  build is not a passing demo; exercise the real code path (Whieldon postmortem lesson).

---

## Setup — Terminal 1 (start first, leave running)

```bash
dotnet run --project src/Pronoia.Simulator -- --scenario bearing-wear --db "C:\full\path\to\src\Pronoia.Mcp\pronoia.db"
```

**What to say:**
> "This is the sensor simulator. It's generating realistic sensor data for PUMP-01 — a centrifugal pump with three sensors: temperature, vibration, and current. The bearing-wear scenario injects a gradual vibration drift, starting healthy and climbing over 30 readings. This mimics what actually happens in industrial equipment — the failure doesn't appear instantly, it develops."

Wait for the tick output to show values climbing. Point out the vibration value increasing.

---

## Demo — Terminal 2 (run the agents)

```bash
dotnet run --project src/Pronoia.Runner -- PUMP-01
```

---

## Walking through the output — what to say at each section

### The agent handoff (console narration)

```
[Diagnostician] Hop 1 — diagnosing 'PUMP-01'...
[Diagnostician] verdict: severity=Drift, flagged=True
[Planner]       Hop 2 — prescribing from diagnosis + grounded procedures...
[Planner]       prescription recorded: urgency=Within48h
```

**Say:**
> "Watch the handoff. This is a two-agent team. The Diagnostician reads the sensors and decides what's wrong. Then it hands its diagnosis to the Maintenance Planner, which decides what a human should do about it — grounded in real maintenance procedures retrieved through Foundry IQ. Two agents, two tool surfaces, one auditable chain. And if nothing is wrong, the Planner never runs at all."

---

### Header

```
Machine:              PUMP-01
Severity:             Drift
Flagged:              True
Timestamp:            2026-06-09T05:12:44...
```

**Say:**
> "Before any AI ran, a deterministic change-detector did a cheap pre-check — it read the last 20 readings, computed the average, and found vibration trending 61% above baseline. Still within the safe range — but drifting fast. Severity: Drift. The expensive AI call only happens because the cheap check said 'worth a closer look.' This is the 2015 PRUSS threshold architecture, kept exactly as-is."

---

### Step 1: Diagnosis (Agent 1 — Diagnostician)

```
--- Step 1: Diagnosis ---
The vibration sensor on PUMP-01 is showing a sustained drift with a recent average
of 3.41 mm/s, which is 62.3% above the baseline of 2.1 mm/s...
Predicted Trajectory: vibration will breach the normal operating range of 3.5 mm/s
in approximately 10 readings...
```

**Say:**
> "This is the Diagnostician. It called three MCP tools in sequence: list_machines to understand the fleet config, get_current_readings to see the detector verdict, and get_sensor_history to examine the last 20 vibration readings. It didn't just read a threshold — it reasoned about a trend and predicted when it will breach. Then it called flag_for_review, which wrote to the review queue. Note what it can't do: it has no recommend_action tool. It can diagnose; it cannot prescribe."

---

### Step 2: Recommended Action (Agent 2 — Maintenance Planner)

```
--- Step 2: Recommended Action ---
Action:   Schedule bearing inspection — vibration trending toward breach
          (Pump Maintenance Manual v2.3 §4.1)
Urgency:  Within48h
```

**Say:**
> "This is the Maintenance Planner — a different agent with a different job. It received the Diagnostician's findings plus maintenance procedures retrieved from the Foundry IQ knowledge base — Azure AI Search, queried by machine type and the sensors that triggered. Its prescription cites the source document. And its tool surface is exactly one tool: recommend_action. It can't re-diagnose, can't read raw sensor data it wasn't given — it prescribes from the diagnosis and the documented procedure."

Pause.

> "Two agents. Two tool surfaces. The Planner can't skip the diagnosis because it never sees the machine without one. And critically — the human still decides. Everything lands in a review queue. Neither agent can shut down the pump, reset a threshold, or acknowledge a fault. The guardrail is the tool surface itself."

---

### Fleet finale

```bash
dotnet run --project src/Pronoia.Runner -- --all
```

**Say:**
> "Same architecture, whole fleet — a pump, an air compressor, an electric motor, in one run. Watch MOTOR-01: it's healthy, so the Diagnostician reports Normal and the Planner is skipped entirely. No fault, no prescription. Adding a fourth machine is a config edit, not code."

---

### Dashboard (Terminal 3)

```bash
dotnet run --project src/Pronoia.Dashboard
# → http://localhost:5221
```

**Say:**
> "Everything the agents produced lands here — the live sensor feed and the human approval queue. The operator sees the diagnosis, the cited recommendation, and approves or rejects. The loop closes with a person, not a model."

---

## If asked about the tech choices

**"What about latency and cost?"** *(asked on the battle stream — expect it)*
> "The architecture answers it three ways. First, the deterministic change-detector runs on every tick — the LLM is never in the hot path; it only wakes when drift or breach is detected. On a healthy fleet, AI cost is zero. Second, the Planner only runs when the Diagnostician flagged something — a healthy machine costs one agent, not two. Third, both agents share one MCP session and one Foundry IQ retrieval per analysis — the grounded context is fetched once and reused. Next step would be caching grounded context by machine-type and fault signature, since the same fault pattern retrieves the same procedures."

**"What's your observability story?"** *(also asked on the battle stream)*
> "Three layers. The console narrates the pipeline live — which agent is active, its verdict, and the handoff. Every flag and recommendation is persisted to SQLite with reasoning and timestamp — the review queue is an audit log, not just a UI. And the dashboard shows the operator everything the agents produced. Every decision that matters is either on screen or in the database — nothing happens silently."

**"Why two agents instead of one?"**
> "Three reasons. Separation of concerns — diagnosis and prescription are different cognitive tasks with different inputs. Least privilege — each agent only gets the tools its role needs, so the role boundary is enforced by architecture, not by prompt. And auditability — when the urgency is wrong, you know which agent to fix. The single-agent pipeline is still in the codebase; switching back is one config value."

**"Why code-first agents instead of Foundry Agent Service portal agents?"**
> "Deliberate. Code-first means the agents are versioned in git, unit-testable, and reviewable in the repo — the orchestration logic is visible, not buried in portal config. It's also what makes the system provider-agnostic. The trade-off is I don't get the portal's playground and traces for free. Migrating to Foundry Agent Service is the natural next step — the orchestrator boundary makes it a lift-and-shift, and the agents' roles and tool surfaces carry over one-to-one."

**"Why Mistral-small and not GPT-4o?"**
> "GPT-4o and GPT-4o-mini both hit quota errors on a new Pay-as-you-go Azure account — zero TPM by default. Phi-4 has a vLLM flag that disables tool calling server-side. Mistral-small works reliably. The architecture is provider-agnostic — switching to GPT-4o when quota is available is one line in appsettings.json."

**"Why .NET and not Python?"**
> "20 years of .NET background. And deliberately — to show that modern AI agent patterns aren't Python-only. Azure AI Foundry, MCP, and the OpenAI SDK all work cleanly in .NET 10."

**"What's the 20-year arc about?"**
> "My first university program in 2006 was a factory monitoring system in assembly language — PIC microcontroller, chemical plant, temperature and level sensors. In 2015 I published an ACM paper on a real-time sensor monitoring system on BeagleBone. In 2026 I built Pronoia. Same pattern three times, twenty years apart. The only thing that changed is what does the deciding."

---

## Closing line

> "Pronoia is Greek for foresight — the opposite of paranoia. The system sees ahead so the operator doesn't have to spiral. That's the whole idea."

---

## Common failure modes to be aware of

| Issue | Cause | Fix |
|-------|-------|-----|
| "unable to open database file" | Relative path for --db | Use full absolute path |
| Diagnosis shows raw JSON | Mistral plain-text tool call | Fixed in code — should auto-recover |
| Step 2 shows "No action required" on a flagged machine | Old DB from before fix | Delete pronoia.db, restart simulator |
| "ApiKey is empty" | User secrets not set | `dotnet user-secrets set "ReasoningAgent:AzureFoundry:ApiKey" "<key>" --project src/Pronoia.Runner` |
