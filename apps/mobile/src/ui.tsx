import { type ReactNode } from 'react';
import { ScrollView, Text, TextInput, View, type TextInputProps, type ViewStyle } from 'react-native';
import Svg, { Circle, Path } from 'react-native-svg';
import { HeroArt, Press, Stagger } from './motion';
import { c, f, font, heroSize, r, s, TAP } from './theme';

/*
 * The patient app's kit: one serif heading in an ink hero, cream cards with a hairline, date tiles, pills, a step tracker, an icon
 * tab bar. Words sit beside every icon, targets are 48 dp or more, and nothing here names a condition or a medicine (EC-APP-09).
 */

// Icons: 24-unit paths, drawn once here so the app needs no icon font and renders the same on a 2 GB Android 8 phone and the web.
const PATHS = {
  home: 'M3 11.5 12 4l9 7.5V20a1 1 0 0 1-1 1h-5v-6H9v6H4a1 1 0 0 1-1-1z',
  pulse: 'M3 12h4l2.5-6 4 12 2.5-6H21',
  calendar: 'M7 3v3M17 3v3M4 9h16M5 5h14a1 1 0 0 1 1 1v13a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V6a1 1 0 0 1 1-1z',
  chat: 'M4 5h16a1 1 0 0 1 1 1v10a1 1 0 0 1-1 1H9l-5 4V6a1 1 0 0 1 1-1z',
  shield: 'M12 3l8 3v6c0 4.5-3.4 8-8 9-4.6-1-8-4.5-8-9V6z',
  lock: 'M7 11V8a5 5 0 0 1 10 0v3M6 11h12a1 1 0 0 1 1 1v8a1 1 0 0 1-1 1H6a1 1 0 0 1-1-1v-8a1 1 0 0 1 1-1z',
  phone: 'M5 4h4l2 5-2.5 1.5a11 11 0 0 0 5 5L15 13l5 2v4a2 2 0 0 1-2 2A16 16 0 0 1 3 6a2 2 0 0 1 2-2z',
  check: 'M5 12.5 10 17 19 7',
  chevron: 'M9 6l6 6-6 6',
  bell: 'M6 16V11a6 6 0 0 1 12 0v5l1.5 2h-15zM10 21h4',
  pill: 'M8.5 3.5 20.5 15.5a4.95 4.95 0 0 1-7 7L1.5 10.5a4.95 4.95 0 0 1 7-7zM7 9l8 8',
  sun: 'M12 4V2M12 22v-2M4 12H2M22 12h-2M5 5l-1.5-1.5M19 19l1.5 1.5M5 19l-1.5 1.5M19 5l1.5-1.5M12 8a4 4 0 1 1 0 8 4 4 0 0 1 0-8z',
  eyeOff: 'M3 3l18 18M10 6.5A10 10 0 0 1 21 12a13 13 0 0 1-3 3.5M6 6.5A13 13 0 0 0 3 12a10 10 0 0 0 11 5.5M9.5 9.5a3.5 3.5 0 0 0 5 5',
  alert: 'M12 3l10 18H2zM12 10v4M12 17.5v.5',
  clock: 'M12 7v5l3 2M12 3a9 9 0 1 1 0 18 9 9 0 0 1 0-18z',
  arrow: 'M5 12h14M13 6l6 6-6 6',
  globe: 'M12 3a9 9 0 1 1 0 18 9 9 0 0 1 0-18zM3 12h18M12 3c3 3 3 15 0 18M12 3c-3 3-3 15 0 18',
  logout: 'M10 4H5a1 1 0 0 0-1 1v14a1 1 0 0 0 1 1h5M15 8l4 4-4 4M19 12H9',
  plus: 'M12 5v14M5 12h14',
  sms: 'M4 6h16v10H8l-4 3zM8 10h8M8 13h5',
  user: 'M12 12a4 4 0 1 0 0-8 4 4 0 0 0 0 8zM4 21a8 8 0 0 1 16 0',
} as const;
export type IconName = keyof typeof PATHS;
export const Icon = ({ name, size = 22, color = c.ink }: { name: IconName; size?: number; color?: string }) => (
  <Svg width={size} height={size} viewBox="0 0 24 24" fill="none" accessibilityElementsHidden importantForAccessibility="no">
    <Path d={PATHS[name]} stroke={color} strokeWidth={1.9} strokeLinecap="round" strokeLinejoin="round" />
  </Svg>
);

// Type. Weight lives in the font file, never in fontWeight.
export const Eyebrow = ({ children, onInk }: { children: ReactNode; onInk?: boolean }) => (
  <Text style={{ fontFamily: font.sansBold, fontSize: f.xs, letterSpacing: 1.2, textTransform: 'uppercase', color: onInk ? c.onInkMuted : c.inkMuted }}>{children}</Text>
);
export const Display = ({ children, onInk }: { children: ReactNode; onInk?: boolean }) => (
  <Text accessibilityRole="header" maxFontSizeMultiplier={1.5} style={{ fontFamily: font.display, fontSize: heroSize, lineHeight: heroSize * 1.15, color: onInk ? c.onInk : c.ink }}>{children}</Text>
);
export const Title = ({ children, onDark }: { children: ReactNode; onDark?: boolean }) => (
  <Text style={{ fontFamily: font.display, fontSize: f.lg, lineHeight: f.lg * 1.3, color: onDark ? c.onInk : c.ink }}>{children}</Text>
);
export const Body = ({ children, muted, onDark, bold }: { children: ReactNode; muted?: boolean; onDark?: boolean; bold?: boolean }) => (
  <Text style={{ fontFamily: bold ? font.sansBold : font.sans, fontSize: f.md, lineHeight: f.md * 1.45, color: onDark ? c.onInk : muted ? c.inkMuted : c.ink }}>{children}</Text>
);
export const Small = ({ children, onDark, tone }: { children: ReactNode; onDark?: boolean; tone?: 'muted' | 'clay' | 'ok' | 'urgent' }) => (
  <Text style={{ fontFamily: font.sans, fontSize: f.sm, lineHeight: f.sm * 1.45, color: onDark ? c.onInkMuted : tone === 'clay' ? c.clay : tone === 'ok' ? c.ok : tone === 'urgent' ? c.urgent : c.inkMuted }}>{children}</Text>
);
/** One number set big, with tabular figures so 118 and 111 line up. */
export const BigNumber = ({ value, unit, onDark }: { value: string; unit?: string; onDark?: boolean }) => (
  <View style={{ flexDirection: 'row', alignItems: 'baseline', gap: s.sm }}>
    <Text style={{ fontFamily: font.display, fontSize: f.display, lineHeight: f.display * 1.1, color: onDark ? c.onInk : c.ink, fontVariant: ['tabular-nums'] }}>{value}</Text>
    {unit ? <Text style={{ fontFamily: font.sans, fontSize: f.sm, color: onDark ? c.onInkMuted : c.inkMuted }}>{unit}</Text> : null}
  </View>
);

// Layout. Every screen is an ink hero with the one heading, then a scroll of cards on paper.
export function Screen({ eyebrow, title, subtitle, chips, children, scroll = true, right }: { eyebrow?: string; title: string; subtitle?: string; chips?: ReactNode; children: ReactNode; scroll?: boolean; right?: ReactNode }) {
  const body = <View style={{ padding: s.md, gap: s.md, paddingBottom: s.xl }}><Stagger>{children}</Stagger></View>;
  return (
    <View style={{ flex: 1, backgroundColor: c.paper }}>
      <View style={{ backgroundColor: c.ink, paddingHorizontal: s.md, paddingTop: s.xl + 4, paddingBottom: s.lg, borderBottomLeftRadius: 28, borderBottomRightRadius: 28, gap: s.sm, overflow: 'hidden' }}>
        <HeroArt />
        <View style={{ flexDirection: 'row', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: s.sm }}>
          {eyebrow ? <Eyebrow onInk>{eyebrow}</Eyebrow> : <View />}
          {right}
        </View>
        <Display onInk>{title}</Display>
        {subtitle ? <Body onDark>{subtitle}</Body> : null}
        {chips ? <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: s.sm, marginTop: s.xs }}>{chips}</View> : null}
      </View>
      {scroll ? <ScrollView style={{ flex: 1 }} contentContainerStyle={{ flexGrow: 1 }} keyboardShouldPersistTaps="handled">{body}</ScrollView> : body}
    </View>
  );
}

export const Section = ({ title, action, children }: { title: string; action?: ReactNode; children: ReactNode }) => (
  <View style={{ gap: s.sm }}>
    <View style={{ flexDirection: 'row', justifyContent: 'space-between', alignItems: 'flex-end', paddingHorizontal: s.xs }}>
      <Eyebrow>{title}</Eyebrow>
      {action}
    </View>
    {children}
  </View>
);

type Tone = 'surface' | 'urgent' | 'ok' | 'ink' | 'clayTint';
const bg: Record<Tone, string> = { surface: c.surface, urgent: c.urgent, ok: c.okTint, ink: c.inkDeep, clayTint: c.clayTint };
export const Card = ({ children, tone = 'surface', accent, onPress, style }: { children: ReactNode; tone?: Tone; accent?: 'clay' | 'ochre' | 'ok'; onPress?: () => void; style?: ViewStyle }) => {
  const rail = accent === 'clay' ? c.clay : accent === 'ochre' ? c.ochre : accent === 'ok' ? c.ok : tone === 'surface' ? c.line : 'transparent';
  const inner = (
    <View style={[{ backgroundColor: bg[tone], borderRadius: r.card, padding: s.md, gap: s.sm, borderWidth: 1, borderColor: tone === 'surface' ? c.line : 'transparent', borderLeftWidth: accent ? 5 : 1, borderLeftColor: rail }, style]}>
      {children}
    </View>
  );
  return onPress ? <Press accessibilityRole="button" onPress={onPress}>{inner}</Press> : inner;
};

/** Weekday, day and month in a clay square, the way a wall calendar shows one day. */
export const DateTile = ({ weekday, day, month, tone = 'clay' }: { weekday: string; day: string; month: string; tone?: 'clay' | 'paper' }) => (
  <View style={{ width: 64, borderRadius: r.tile, backgroundColor: tone === 'clay' ? c.clay : c.paper, alignItems: 'center', paddingVertical: s.sm }}>
    <Text style={{ fontFamily: font.sansBold, fontSize: f.xs, color: tone === 'clay' ? c.onClay : c.inkMuted, textTransform: 'uppercase', letterSpacing: 0.8 }}>{weekday}</Text>
    <Text style={{ fontFamily: font.display, fontSize: f.xl - 2, lineHeight: f.xl + 2, color: tone === 'clay' ? c.onClay : c.ink }}>{day}</Text>
    <Text style={{ fontFamily: font.sans, fontSize: f.xs, color: tone === 'clay' ? c.onClay : c.inkMuted }}>{month}</Text>
  </View>
);

type PillTone = 'clay' | 'ochre' | 'ok' | 'urgent' | 'neutral' | 'onInk';
export const Pill = ({ children, tone = 'neutral', icon }: { children: ReactNode; tone?: PillTone; icon?: IconName }) => {
  const [b, t] = tone === 'clay' ? [c.clayTint, c.clay] : tone === 'ochre' ? [c.ochreTint, c.onOchreTint] : tone === 'ok' ? [c.okTint, c.ok] : tone === 'urgent' ? [c.urgentTint, c.urgent] : tone === 'onInk' ? ['rgba(247,241,232,0.12)', c.onInk] : [c.paper, c.ink];
  return (
    <View style={{ flexDirection: 'row', alignItems: 'center', gap: 6, backgroundColor: b, borderRadius: r.pill, paddingVertical: 6, paddingHorizontal: 12, alignSelf: 'flex-start' }}>
      {icon ? <Icon name={icon} size={16} color={t} /> : null}
      <Text style={{ fontFamily: font.sansBold, fontSize: f.sm, color: t }}>{children}</Text>
    </View>
  );
};

/** A list row: icon in a soft square, a title, a line under it, and a chevron or a control on the right. */
export const Row = ({ icon, title, sub, right, below, onPress, last, tone = 'clay' }: { icon: IconName; title: string; sub?: string; right?: ReactNode; below?: ReactNode; onPress?: () => void; last?: boolean; tone?: 'clay' | 'ok' | 'urgent' | 'neutral' }) => {
  const [b, t] = tone === 'ok' ? [c.okTint, c.ok] : tone === 'urgent' ? [c.urgentTint, c.urgent] : tone === 'neutral' ? [c.paper, c.ink] : [c.clayTint, c.clay];
  const inner = (
    <View style={{ flexDirection: 'row', alignItems: below ? 'flex-start' : 'center', gap: s.md, paddingVertical: s.sm + 2, borderBottomWidth: last ? 0 : 1, borderBottomColor: c.line, minHeight: TAP + 8 }}>
      <View style={{ width: 44, height: 44, borderRadius: 12, backgroundColor: b, alignItems: 'center', justifyContent: 'center' }}><Icon name={icon} color={t} /></View>
      <View style={{ flex: 1, gap: 2 }}><Body bold>{title}</Body>{sub ? <Small>{sub}</Small> : null}{below ? <View style={{ marginTop: s.sm, alignSelf: 'flex-start' }}>{below}</View> : null}</View>
      {right ?? (onPress ? <Icon name="chevron" color={c.inkMuted} size={20} /> : null)}
    </View>
  );
  return onPress ? <Press accessibilityRole="button" accessibilityLabel={title} onPress={onPress}>{inner}</Press> : inner;
};

/** The step tracker from the design: what has happened and what comes next, dots joined by a line. */
export const Steps = ({ steps }: { steps: { label: string; done: boolean; when?: string }[] }) => (
  <View>
    {steps.map((st, i) => (
      <View key={i} style={{ flexDirection: 'row', gap: s.md, minHeight: 40 }}>
        <View style={{ width: 20, alignItems: 'center' }}>
          <View style={{ width: 18, height: 18, borderRadius: 9, backgroundColor: st.done ? c.ok : c.surface, borderWidth: 2, borderColor: st.done ? c.ok : c.lineStrong, alignItems: 'center', justifyContent: 'center' }}>{st.done ? <Icon name="check" size={12} color={c.surface} /> : null}</View>
          {i < steps.length - 1 ? <View style={{ flex: 1, width: 2, backgroundColor: st.done ? c.ok : c.line, marginVertical: 2 }} /> : null}
        </View>
        <View style={{ flex: 1, paddingBottom: s.sm }}>
          <Text style={{ fontFamily: st.done ? font.sansBold : font.sans, fontSize: f.sm + 1, color: st.done ? c.ink : c.inkMuted }}>{st.label}</Text>
          {st.when ? <Small>{st.when}</Small> : null}
        </View>
      </View>
    ))}
  </View>
);

export const Button = ({ label, onPress, tone = 'clay', disabled, icon, compact }: { label: string; onPress: () => void; tone?: 'clay' | 'quiet' | 'urgent' | 'ghost' | 'onInk'; disabled?: boolean; icon?: IconName; compact?: boolean }) => {
  const [b, t, border] = tone === 'clay' ? [c.clay, c.onClay, c.clay] : tone === 'urgent' ? [c.urgent, c.onUrgent, c.urgent] : tone === 'quiet' ? [c.surface, c.ink, c.lineStrong] : tone === 'onInk' ? [c.onInk, c.ink, c.onInk] : ['transparent', c.clay, 'transparent'];
  return (
    <Press accessibilityRole="button" accessibilityLabel={label} disabled={disabled} onPress={onPress}
      style={{ minHeight: compact ? TAP : TAP + 8, flexDirection: 'row', gap: s.sm, justifyContent: 'center', alignItems: 'center', paddingHorizontal: compact ? s.md : s.lg, borderRadius: r.button, backgroundColor: b, borderWidth: 1, borderColor: border, opacity: disabled ? 0.45 : 1 }}>
      {icon ? <Icon name={icon} size={20} color={t} /> : null}
      <Text style={{ fontFamily: font.sansBold, fontSize: f.md, color: t }}>{label}</Text>
    </Press>
  );
};

export const Field = ({ label, hint, big, ...props }: TextInputProps & { label: string; hint?: string; big?: boolean }) => (
  <View style={{ gap: s.xs, flex: big ? 1 : undefined }}>
    <Text style={{ fontFamily: font.sansBold, fontSize: f.sm, color: c.inkMuted }}>{label}</Text>
    <TextInput accessibilityLabel={label} placeholderTextColor={c.lineStrong} {...props}
      style={{ minHeight: big ? 72 : TAP + 8, fontFamily: font.sans, fontSize: big ? f.xl : f.lg, color: c.ink, backgroundColor: c.surface, borderRadius: r.button, borderWidth: 1.5, borderColor: c.lineStrong, paddingHorizontal: s.md, textAlign: big ? 'center' : 'left' }} />
    {hint ? <Small>{hint}</Small> : null}
  </View>
);

/** Honest about the network, in one quiet line: a dot, then "Everything sent" or "n saved on this phone". */
export const SyncLine = ({ online, text }: { online: boolean; text: string }) => (
  <View style={{ flexDirection: 'row', alignItems: 'center', gap: s.sm, paddingHorizontal: s.xs }}>
    <Svg width={10} height={10}><Circle cx={5} cy={5} r={5} fill={online ? c.ok : c.ochre} /></Svg>
    <Small>{text}</Small>
  </View>
);

export const Brand = ({ name, onInk }: { name: string; onInk?: boolean }) => (
  <View style={{ flexDirection: 'row', alignItems: 'center', gap: s.sm }}>
    <View style={{ width: 28, height: 28, borderRadius: 8, backgroundColor: c.clay, alignItems: 'center', justifyContent: 'center' }}><Icon name="sun" size={16} color={c.onClay} /></View>
    <Text style={{ fontFamily: font.sansBold, fontSize: f.md, color: onInk ? c.onInk : c.ink }}>{name}</Text>
  </View>
);
