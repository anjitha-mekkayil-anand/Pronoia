# Electric Motor — Electrical Fault Patterns

## Symptom signature: insulation degradation
- Current drifts upward (+20–30%) over a sustained window.
- Temperature follows the current rise — I²R losses heat the windings.
- Vibration typically stays near baseline in the early stage — this is what separates
  an electrical fault from a mechanical one.

## Why this happens
Winding insulation degrades with heat, moisture, and age. As insulation resistance
drops, leakage current rises, which produces more heat, which degrades insulation
further — a self-accelerating loop. The thermal rule of thumb: every 10 °C above
rated temperature roughly halves insulation life.

## Inspection procedure
1. Confirm the pattern: current drift with temperature following, vibration flat.
2. Check load first — rule out a genuine process overload before suspecting the motor.
3. Measure insulation resistance (megohmmeter test) phase-to-ground with the motor
   isolated. Compare against the previous test record, not just the absolute minimum.
4. Check terminal connections for hot spots (thermal camera if available) — a loose
   connection mimics winding faults.
5. Check phase current balance — imbalance above ~5% between phases points at supply
   or winding asymmetry.

## Urgency guide
| Condition | Urgency |
|-----------|---------|
| Current drift 10–20%, temperature normal | Monitor — recheck load and log |
| Current drift 20–30%, temperature following | Within48h — schedule insulation test |
| Current above normal range max | Within24h |
| Current and temperature both in breach | Immediate — isolate and test before restart |

## What NOT to do
Do not restart a motor that tripped on overcurrent without an insulation test.
A restart into a degraded winding is the most common way a repairable motor
becomes a rewind.
