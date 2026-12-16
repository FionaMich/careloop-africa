import { Redirect } from 'expo-router';
import { useApp } from '../src/app-state';
import { Body, Screen } from '../src/ui';

export default function Index() {
  const { ready, token, hasPin, locked, t } = useApp();
  if (!ready) return <Screen title={t.appName}><Body muted>…</Body></Screen>;
  if (!token) return <Redirect href="/sign-in" />;
  if (!hasPin) return <Redirect href="/set-pin" />;
  if (locked) return <Redirect href="/lock" />;
  return <Redirect href="/(tabs)" />;
}
