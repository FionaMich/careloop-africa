import { useFonts } from 'expo-font';
import { Stack } from 'expo-router';
import { StatusBar } from 'expo-status-bar';
import { useEffect } from 'react';
import { AppState, View } from 'react-native';
import { AppProvider, useApp } from '../src/app-state';
import { c, FONT_FILES } from '../src/theme';

function LockOnBackground() {
  const { lock } = useApp();
  // Leaving the app locks it at once: a shared phone picked up a minute later shows the PIN screen, not the notes.
  useEffect(() => { const sub = AppState.addEventListener('change', (st) => { if (st !== 'active') lock(); }); return () => sub.remove(); }, [lock]);
  return null;
}

export default function RootLayout() {
  const [fontsReady] = useFonts(FONT_FILES);
  if (!fontsReady) return <View style={{ flex: 1, backgroundColor: c.ink }} />; // the hero's colour, so nothing flashes
  return (
    <AppProvider>
      <LockOnBackground />
      <StatusBar style="light" />
      <Stack screenOptions={{ headerShown: false, contentStyle: { backgroundColor: c.paper } }} />
    </AppProvider>
  );
}
