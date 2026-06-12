# Temperature Fault Patterns — All Machine Types

## How to read thermal trends
Temperature is a lagging indicator — by the time it moves, the underlying cause
(friction, restricted cooling, electrical losses) has been active for a while.
A temperature drift that *follows* another sensor's drift points to that sensor's
fault as the root cause. A temperature drift that leads alone points to cooling
or load problems.

## Safe operating context for this fleet
| Machine | Baseline | Normal range | Notes |
|---------|----------|--------------|-------|
| Centrifugal pump | 65 °C | 55–75 °C | Above 75 °C the mechanical seal is at risk |
| Air compressor | 80 °C | 70–95 °C | Discharge temperature is the critical figure |
| Electric motor | 55 °C | 45–70 °C | Every 10 °C over rating roughly halves insulation life |

## Pattern interpretation
| Pattern | Likely cause |
|---------|-------------|
| Temperature up, vibration up first | Mechanical friction (bearing, seal) — treat the vibration fault |
| Temperature up alone, fast ramp | Cooling loss or flow restriction |
| Temperature up, current up | Overload or electrical losses (motor insulation, compressor valves) |
| Temperature cycling abnormally | Thermostat / cooling control hunting |

## Inspection procedure
1. Identify whether temperature leads or follows the other sensors — this sets the path.
2. If leading: check cooling circuit, coolant level, heat exchanger, ambient conditions.
3. If following vibration: treat as a mechanical fault, see the vibration guide.
4. If following current: check load conditions and electrical health.

## Urgency guide
Sustained operation above the normal range max should always be Immediate or Within24h —
thermal damage is cumulative and largely irreversible (seals, insulation, lubricant life).
