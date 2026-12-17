import { Tabs } from 'expo-router';
import { Text } from 'react-native';
import { useApp } from '../../src/app-state';
import tokens from '../../../design-tokens/tokens.json';
import { c, f, font } from '../../src/theme';
import { Icon, type IconName } from '../../src/ui';

/** Five tabs, each an icon with its word under it; the word alone still fits a 360 by 640 screen at 200% text (EC-APP-09). */
export default function TabLayout() {
  const { t } = useApp();
  // Tab words may grow to 1.3 times, not 2: five words must still sit side by side on a 360 px screen at 200% text (EC-APP-09).
  const label = Math.min(f.xs - 1, Math.round((tokens.font.sizes.xs - 1) * 1.2));
  const barHeight = 62 + Math.round(label * 1.4);
  const tab = (title: string, icon: IconName) => ({
    title,
    tabBarIcon: ({ focused }: { focused: boolean }) => <Icon name={icon} size={24} color={focused ? c.clay : c.inkMuted} />,
    tabBarLabel: ({ focused }: { focused: boolean }) => <Text numberOfLines={1} maxFontSizeMultiplier={1.2} style={{ fontFamily: focused ? font.sansBold : font.sans, fontSize: label, lineHeight: Math.round(label * 1.4), color: focused ? c.clay : c.inkMuted }}>{title}</Text>,
  });
  return (
    <Tabs screenOptions={{ headerShown: false, tabBarStyle: { backgroundColor: c.surface, borderTopColor: c.line, height: barHeight, paddingTop: 8, paddingBottom: 10 }, tabBarActiveTintColor: c.clay, tabBarItemStyle: { gap: 2 } }}>
      <Tabs.Screen name="index" options={tab(t.today, 'home')} />
      <Tabs.Screen name="readings" options={tab(t.readings, 'pulse')} />
      <Tabs.Screen name="visits" options={tab(t.tabVisits, 'calendar')} />
      <Tabs.Screen name="loops" options={tab(t.tabLoops, 'chat')} />
      <Tabs.Screen name="privacy" options={tab(t.privacy, 'shield')} />
    </Tabs>
  );
}
