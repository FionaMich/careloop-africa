import { Tabs } from 'expo-router';
import { Text } from 'react-native';
import { useApp } from '../../src/app-state';
import { c, f } from '../../src/theme';

/** Words, not icons: every tab has a label, and a label alone is enough on a 360 by 640 screen at 200% text. */
export default function TabLayout() {
  const { t } = useApp();
  const label = (title: string) => ({ title, tabBarIcon: () => null, tabBarLabel: ({ focused }: { focused: boolean }) => <Text style={{ fontSize: f.xs, fontWeight: focused ? '700' : '500', color: focused ? c.clay : c.inkMuted }}>{title}</Text> });
  return (
    <Tabs screenOptions={{ headerShown: false, tabBarStyle: { backgroundColor: c.surface, borderTopColor: c.line, height: 64 }, tabBarActiveTintColor: c.clay }}>
      <Tabs.Screen name="index" options={label(t.today)} />
      <Tabs.Screen name="readings" options={label(t.readings)} />
      <Tabs.Screen name="visits" options={label(t.visits)} />
      <Tabs.Screen name="loops" options={label(t.loops)} />
      <Tabs.Screen name="privacy" options={label(t.privacy)} />
    </Tabs>
  );
}
