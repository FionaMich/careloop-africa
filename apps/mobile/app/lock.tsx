import { useRouter } from 'expo-router';
import { useState } from 'react';
import { useApp } from '../src/app-state';
import { Button, Card, Field, Pill, Screen, Small } from '../src/ui';

/** The lock screen says nothing about what is behind it. */
export default function Lock() {
  const router = useRouter();
  const { t, unlock } = useApp();
  const [pin, setPin] = useState(''); const [msg, setMsg] = useState<string | null>(null);
  return (
    <Screen eyebrow={t.appName} title={t.welcomeBack} right={<Pill tone="onInk" icon="lock">{t.discreetTitle}</Pill>}>
      <Card>
        <Field label={t.enterPin} keyboardType="number-pad" secureTextEntry value={pin} onChangeText={setPin} maxLength={6} big placeholder="••••" />
        <Button label={t.unlock} icon="lock" disabled={pin.length < 4} onPress={async () => {
          const r = await unlock(pin); setPin('');
          if (r === 'ok') router.replace('/(tabs)');
          else if (r === 'wiped') { setMsg(t.wipedAfterPins); router.replace('/sign-in'); }
          else setMsg(t.wrongPin);
        }} />
        {msg ? <Small tone="urgent">{msg}</Small> : null}
      </Card>
    </Screen>
  );
}
