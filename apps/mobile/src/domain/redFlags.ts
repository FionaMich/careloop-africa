/** Thresholds arrive from patient-api with every sync (from the country pack); these defaults are used before the first sync. */
export interface Thresholds { bloodPressure: { redFlagSystolic: number; redFlagDiastolic: number; abnormalSystolic: number; abnormalDiastolic: number; impossibleSystolicAbove: number; impossibleSystolicBelow: number } }
export const DEFAULT_THRESHOLDS: Thresholds = { bloodPressure: { redFlagSystolic: 180, redFlagDiastolic: 110, abnormalSystolic: 140, abnormalDiastolic: 90, impossibleSystolicAbove: 300, impossibleSystolicBelow: 50 } };

export type Band = 'impossible' | 'red-flag' | 'high' | 'in-range';

/**
 * The red-flag path skips every model and shows the emergency number (EC-APP-07). An impossible value is a typing error,
 * never an emergency (EC-LOOP-05).
 */
export function bandFor(systolic: number, diastolic: number, t: Thresholds = DEFAULT_THRESHOLDS): Band {
  const bp = t.bloodPressure;
  if (!Number.isFinite(systolic) || !Number.isFinite(diastolic)) return 'impossible';
  if (systolic > bp.impossibleSystolicAbove || systolic < bp.impossibleSystolicBelow || diastolic >= systolic || diastolic < 20) return 'impossible';
  if (systolic >= bp.redFlagSystolic || diastolic >= bp.redFlagDiastolic) return 'red-flag';
  if (systolic >= bp.abnormalSystolic || diastolic >= bp.abnormalDiastolic) return 'high';
  return 'in-range';
}
