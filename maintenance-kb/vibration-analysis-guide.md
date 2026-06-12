# Vibration Analysis Guide — All Machine Types

## How to read vibration trends
A single elevated reading is noise. A sustained drift across 10+ readings is signal.
Rate of change matters more than absolute value: +2% per reading compounding is a
developing fault; a one-off spike that returns to baseline is usually process-induced.

## Typical velocity (mm/s RMS) interpretation
General severity zones used for rotating machinery (aligned with ISO 10816 practice —
verify against the specific machine class before hard limits are set):

| Zone | Meaning |
|------|---------|
| Within baseline ±10% | Normal operation |
| Drift 10–30% above baseline | Early-stage fault developing — trend and plan |
| Drift 30%+ or above normal range | Damage likely progressing — intervene |
| Sustained breach of normal range max | Risk of secondary damage — act now |

## Baseline context for this fleet
- Centrifugal pumps: baseline ~2.1 mm/s, normal up to 3.5 mm/s
- Air compressors: baseline ~3.2 mm/s, normal up to 5.0 mm/s — reciprocating elements
  run inherently rougher than pure rotation
- Electric motors: baseline ~1.8 mm/s, normal up to 3.0 mm/s — motors should run smooth;
  drift here points at bearings, imbalance, or misalignment

## Common causes by pattern
| Pattern | Likely cause |
|---------|-------------|
| Vibration up, temperature follows, current stable | Bearing wear |
| Vibration up, current up together | Misalignment or imbalance loading the motor |
| Vibration and temperature up together on compressor | Seal or valve degradation |
| Vibration up only after restart | Soft foot or thermal growth — check mounting |

## Recommended response
Always pair a vibration finding with the sensor history (20+ readings) before
prescribing action. Cite the observed drift percentage and the time-to-breach at the
current rate when setting urgency.
