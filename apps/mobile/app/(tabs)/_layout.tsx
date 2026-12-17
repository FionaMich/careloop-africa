import { Tabs } from 'expo-router';
import { Text } from 'react-native';
import { useApp } from '../../src/app-state';
import { c, f, font } from '../../src/theme';
import { Icon, type IconName } from '../../src/ui';

/** Five tabs, each an icon with its word under it; the word alone still fits a 360 by 640 screen at 200% text (EC-APP-09). */
export default function TabLayout() {
  const { t } = useApp();
  const tab = (title: string, icon: IconName) => ({
    title,
    tabBarIcon: ({ focused }: { focused: boolean }) => <Icon name={icon} size={24} color={focused ? c.clay : c.inkMuted} />,
    tabBarLabel: ({ focused }: { focused: boolean }) => <Text numberOfLines={1} style={{ fontFamily: focused ? font.sansBold : font.sans, fontSize: f.xs - 1, color: focused ? c.clay : c.inkMuted }}>{title}</Text>,
  });
  return (
    <Tabs screenOptions={{ headerShown: false, tabBarStyle: { backgroundColor: c.surface, borderTopColor: c.line, height: 74, paddingTop: 8, paddingBottom: 10 }, tabBarActiveTintColor: c.clay, tabBarItemStyle: { gap: 2 } }}>
      <Tabs.Screen name="index" options={tab(t.today, 'home')} />
      <Tabs.Screen name="readings" options={tab(t.readings, 'pulse')} />
      <Tabs.Screen name="visits" options={tab(t.tabVisits, 'calendar')} />
      <Tabs.Screen name="loops" options={tab(t.tabLoops, 'chat')} />
      <Tabs.Screen name="privacy" options={tab(t.privacy, 'shield')} />
    </Tabs>
  );
}
