import { Pressable, Text, TextInput, View, type TextInputProps } from 'react-native';
import { c, f, r, s, TAP } from './theme';

/** Large targets, labelled icons avoided altogether: words only, so 200% text still reads (EC-APP-09). */
export const Screen = ({ children, title }: { children: React.ReactNode; title: string }) => (
  <View style={{ flex: 1, backgroundColor: c.paper, padding: s.md, gap: s.md }}>
    <Text accessibilityRole="header" style={{ fontSize: f.xl, fontWeight: '700', color: c.ink }}>{title}</Text>
    {children}
  </View>
);

export const Card = ({ children, tone = 'surface' }: { children: React.ReactNode; tone?: 'surface' | 'urgent' | 'ok' }) => (
  <View style={{ backgroundColor: tone === 'urgent' ? c.urgent : tone === 'ok' ? c.ok : c.surface, borderRadius: r.card, padding: s.md, gap: s.sm, borderWidth: 1, borderColor: c.line }}>{children}</View>
);

export const Body = ({ children, muted, onDark }: { children: React.ReactNode; muted?: boolean; onDark?: boolean }) => (
  <Text style={{ fontSize: f.md, lineHeight: f.md * 1.45, color: onDark ? c.onUrgent : muted ? c.inkMuted : c.ink }}>{children}</Text>
);

export const Button = ({ label, onPress, tone = 'clay', disabled }: { label: string; onPress: () => void; tone?: 'clay' | 'quiet' | 'urgent'; disabled?: boolean }) => (
  <Pressable accessibilityRole="button" accessibilityLabel={label} disabled={disabled} onPress={onPress}
    style={({ pressed }) => ({ minHeight: TAP + 8, justifyContent: 'center', alignItems: 'center', paddingHorizontal: s.lg, borderRadius: r.button, opacity: disabled ? 0.5 : pressed ? 0.85 : 1,
      backgroundColor: tone === 'clay' ? c.clay : tone === 'urgent' ? c.urgent : 'transparent', borderWidth: tone === 'quiet' ? 1 : 0, borderColor: c.line })}>
    <Text style={{ fontSize: f.md, fontWeight: '600', color: tone === 'quiet' ? c.ink : c.onClay }}>{label}</Text>
  </Pressable>
);

export const Field = ({ label, ...props }: TextInputProps & { label: string }) => (
  <View style={{ gap: s.xs }}>
    <Text style={{ fontSize: f.sm, color: c.inkMuted }}>{label}</Text>
    <TextInput accessibilityLabel={label} {...props} style={{ minHeight: TAP + 8, fontSize: f.lg, color: c.ink, backgroundColor: c.surface, borderRadius: r.button, borderWidth: 1, borderColor: c.line, paddingHorizontal: s.md }} />
  </View>
);
