import { Redirect } from 'expo-router';
import { View } from 'react-native';
import { useApp } from '../src/app-state';
import { c } from '../src/theme';
import { Brand } from '../src/ui';

export default function Index() {
  const { ready, token, hasPin, locked, t } = useApp();
  if (!ready) return <View style={{ flex: 1, backgroundColor: c.ink, alignItems: 'center', justifyContent: 'center' }}><Brand name={t.appName} onInk /></View>;
  if (!token) return <Redirect href="/sign-in" />;
  if (!hasPin) return <Redirect href="/set-pin" />;
  if (locked) return <Redirect href="/lock" />;
  return <Redirect href="/(tabs)" />;
}
