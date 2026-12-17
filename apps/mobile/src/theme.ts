import tokens from '../../design-tokens/tokens.json';

/** Clay and ink, shared with the worklist and the phone simulator (apps/design-tokens). */
export const c = tokens.color;
export const r = tokens.radius;
export const s = tokens.space;
export const f = tokens.font.sizes;
export const TAP = tokens.tap.min;

/**
 * Noto Sans for everything a patient reads (it carries Kiswahili, isiZulu, Hausa and Yoruba marks) and Noto Serif Display for the
 * one large heading on each screen. The names are the keys given to expo-font in app/_layout.tsx; weight comes from the file, so
 * no fontWeight is set anywhere, which stops browsers from faking a second bold on top.
 */
export const font = { sans: 'NotoSans', sansBold: 'NotoSans-Bold', display: 'NotoSerifDisplay-Bold' } as const;

export const FONT_FILES = {
  [font.sans]: require('../assets/fonts/NotoSans-Regular.ttf'),
  [font.sansBold]: require('../assets/fonts/NotoSans-Bold.ttf'),
  [font.display]: require('../assets/fonts/NotoSerifDisplay-Bold.ttf'),
};

/** Dates the way a person says them: "Fri 18 Dec", "Thursday 17 December". The clinic's dates arrive as yyyy-mm-dd. */
export function dateShort(iso: string | null | undefined, lang: string): string {
  if (!iso) return '';
  return new Date(iso + (iso.length === 10 ? 'T12:00:00' : '')).toLocaleDateString(lang === 'sw' ? 'sw-KE' : 'en-KE', { weekday: 'short', day: 'numeric', month: 'short' });
}
export function dateLong(d: Date, lang: string): string {
  return d.toLocaleDateString(lang === 'sw' ? 'sw-KE' : 'en-KE', { weekday: 'long', day: 'numeric', month: 'long' });
}
export function dateParts(iso: string, lang: string): { weekday: string; day: string; month: string } {
  const d = new Date(iso + (iso.length === 10 ? 'T12:00:00' : ''));
  const locale = lang === 'sw' ? 'sw-KE' : 'en-KE';
  return { weekday: d.toLocaleDateString(locale, { weekday: 'short' }), day: String(d.getDate()), month: d.toLocaleDateString(locale, { month: 'short' }) };
}
export function timeShort(iso: string | null, lang: string): string {
  return iso ? new Date(iso).toLocaleTimeString(lang === 'sw' ? 'sw-KE' : 'en-KE', { hour: '2-digit', minute: '2-digit' }) : '';
}
