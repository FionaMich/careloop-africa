import { useRouter } from 'expo-router';
import { useState } from 'react';
import { useApp } from '../src/app-state';
import { Body, Button, Card, Field, Screen } from '../src/ui';

/** The lock screen says nothing about what is behind it. */
export default function Lock() {
  const router = useRouter();
  const { t, unlock } = useApp();
  const [pin, setPin] = useState(''); const [msg, setMsg] = useState<string | null>(null);
  return (
    <Screen title={t.appName}>
      <Card>
        <Field label={t.enterPin} keyboardType="number-pad" secureTextEntry value={pin} onChangeText={setPin} maxLength={6} />
        <Button label={t.verify} disabled={pin.length < 4} onPress={async () => {
          const r = await unlock(pin); setPin('');
          if (r === 'ok') router.replace('/(tabs)');
          else if (r === 'wiped') { setMsg(t.wipedAfterPins); router.replace('/sign-in'); }
          else setMsg(t.wrongPin);
        }} />
        {msg ? <Body muted>{msg}</Body> : null}
      </Card>
    </Screen>
  );
}
