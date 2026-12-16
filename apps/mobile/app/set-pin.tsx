import { useRouter } from 'expo-router';
import { useState } from 'react';
import { useApp } from '../src/app-state';
import { Body, Button, Card, Field, Screen } from '../src/ui';

export default function SetPin() {
  const router = useRouter();
  const { t, setPin } = useApp();
  const [a, setA] = useState(''); const [b, setB] = useState('');
  return (
    <Screen title={t.appName}>
      <Card>
        <Field label={t.setPin} keyboardType="number-pad" secureTextEntry value={a} onChangeText={setA} maxLength={6} />
        <Field label={t.confirmPin} keyboardType="number-pad" secureTextEntry value={b} onChangeText={setB} maxLength={6} />
        <Button label={t.save} disabled={a.length < 4 || a !== b} onPress={async () => { await setPin(a); router.replace('/(tabs)'); }} />
        <Body muted>{t.discreetModeOn}</Body>
      </Card>
    </Screen>
  );
}
