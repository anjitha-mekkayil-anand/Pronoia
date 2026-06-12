# Air Compressor — Compression and Seal Fault Patterns

## Symptom signature: seal / valve degradation
- Vibration and Temperature drift upward *together* (+20–30% each) over a sustained
  window — the co-drift is the signature.
- Current may rise slightly as the compressor works harder for the same output.
- Compare with pump bearing wear, where vibration clearly leads and temperature lags.

## Why this happens
Worn seals and leaking valves let compressed air recirculate internally. The compressor
re-compresses the same air, which raises discharge temperature, while the disturbed
flow and pressure pulsation raise vibration. Output pressure for a given load drops —
if duty cycle data is available, a rising load factor confirms the diagnosis.

## Inspection procedure
1. Confirm co-drift: vibration and temperature trending together across 15+ readings.
2. Check discharge pressure against the rated figure at a known load — a shortfall
   confirms internal leakage.
3. Inspect/listen at the valve heads — leaking valves tick or hiss at running speed.
4. Check oil level and condition — degraded oil raises both friction and temperature
   and can mimic seal wear.
5. Inspect piston rings / rotary seals per the maintenance manual at the next
   scheduled stop if the trend persists.

## Urgency guide
| Condition | Urgency |
|-----------|---------|
| Co-drift 10–20%, output normal | Monitor — log and recheck within a week |
| Co-drift 20–30% | Within48h — schedule valve/seal inspection |
| Either sensor above its normal range max | Within24h |
| Discharge temperature in breach | Immediate — overtemperature degrades oil and risks carbon buildup |

## Safety note
Discharge overtemperature on an oil-lubricated compressor is a fire-precursor
condition (carbonised oil deposits). Treat sustained temperature breach as
Immediate regardless of vibration state.
