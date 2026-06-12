# Pronoia — Plain English Explainer

*For someone who has never heard of MCP, AI agents, or predictive maintenance.*

---

## The problem in one sentence

Machines don't just break. They warn you first — through data — and nobody notices until it's too late.

---

## What is predictive maintenance?

A pump in a factory has three sensors: temperature, vibration, current draw. When a bearing starts wearing out, the vibration climbs. Slowly. It's still within the "safe" range — but it's trending upward, and in two days it will breach.

Traditional systems only alert when the value goes *outside* the safe range — by which point the bearing is already failing. That's reactive.

Predictive maintenance catches the **trend before the breach**. Foresight, not reaction.

That's the problem Pronoia solves.

---

## What is Pronoia?

Pronoia is a system that:

1. **Watches** sensor data from an industrial machine (temperature, vibration, current)
2. **Detects** when sensors are drifting — trending toward a problem while still technically "safe"
3. **Wakes an AI agent** to reason about what's happening
4. **Gets two answers:** what's wrong, and what the operator should do about it
5. **Puts it in a queue** for a human to approve before any action is taken

The human always decides. The AI does the analysis.

---

## What is an AI agent?

A regular AI (like asking ChatGPT a question) takes your input and gives you a response. Done.

An AI **agent** can also *use tools* — it can call functions, read databases, take actions — and it decides for itself which tools to call and in what order.

In Pronoia, the agent has five tools:
- `list_machines` — what machines exist, what sensors they have
- `get_current_readings` — what are the sensors reading right now
- `get_sensor_history` — what have the sensors been reading for the past 20 minutes
- `flag_for_review` — write a fault entry to the review queue
- `recommend_action` — write a recommended maintenance action

The agent decides which tools to call, in what order, based on what it finds. It's not following a fixed script.

---

## What is the "two-hop reasoning"?

Most systems do one thing: detect a fault. Pronoia does two:

**Hop 1 — Diagnose:**
The agent reads the sensor data, looks at the trend, figures out what's wrong, and writes a fault entry: *"Vibration on PUMP-01 is 61% above baseline and climbing. Bearing wear developing."*

**Hop 2 — Prescribe:**
Now the agent asks a different question: *"Given what I just found — what should a human actually do?"* It considers the severity, the rate of change, the predicted trajectory — and writes a specific action: *"Schedule bearing inspection within 48 hours."*

These are two separate, explicit steps. The agent cannot skip straight to the prescription — it has to earn it by diagnosing first.

This matters because operators don't just need to know something is wrong. They need to know **what to do and how urgently**.

---

## What is MCP?

MCP (Model Context Protocol) is a standard way for AI agents to connect to tools and data sources.

Think of it like USB for AI: instead of every AI system needing custom integrations for every data source, MCP gives a standard plug. The agent connects to an MCP server, gets a list of available tools, and can call them.

In Pronoia, the MCP server exposes the five tools above. The agent connects to it, lists the tools, and decides which to call. The MCP server reads from the SQLite database and writes back the agent's findings.

---

## What is the "cheap pre-filter"?

LLM calls cost money and take time. Running an AI agent on every sensor reading (one per second, per sensor) would be wasteful.

Before the agent runs, a simple .NET algorithm checks the sensor data:
- Is the recent average outside the normal range? → **Breach**
- Is the recent average more than 15% above baseline, but still within range? → **Drift** (the predictive catch)
- Otherwise → **Normal**

The AI only wakes up when something is worth investigating. This mirrors the architecture from a 2015 paper the same developer published — the threshold layer kept exactly as-is, the reasoning layer added on top.

---

## Why .NET? Why not Python?

The developer's background is 20 years of .NET. The project is also deliberately built to show that modern AI agent patterns are not Python-only — Azure AI Foundry, MCP, and the OpenAI SDK all work cleanly in .NET 10.

---

## The 20-year story

This project didn't start from a hackathon brief. It started when the developer found her first university program — a factory monitoring system she wrote in assembly language in 2006, age 21. Then found a published academic paper from 2015 describing the same pattern on different hardware. Then looked at what she was building in 2026.

Same instinct. Three times. Twenty years apart.

The only thing that changed is what does the deciding:
- 2006: hardcoded threshold comparison
- 2015: configurable threshold + push alert
- 2026: AI reasoning over the trend

Pronoia is the name for the Greek opposite of paranoia: foresight, providence, seeing ahead. The system was named for what it does and for the week it was built — the week the developer stopped spiralling and started seeing ahead.

---

## What does the output look like?

```
Machine:              PUMP-01
Severity:             Drift
Flagged:              True

--- Step 1: Diagnosis ---
The vibration sensor on PUMP-01 is showing a sustained drift with a recent average
of 3.39 mm/s, which is 61.2% above the baseline of 2.1 mm/s. This sustained drift
indicates a developing fault that warrants attention.

--- Step 2: Recommended Action ---
Action:   Schedule bearing inspection — vibration trending toward breach within 48 hours
Urgency:  Within48h
```

Two clear outputs. Two distinct reasoning steps. One human decision to make.
