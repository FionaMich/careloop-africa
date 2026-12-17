import { useRouter } from 'expo-router';
import { useState } from 'react';
import { View } from 'react-native';
import { useApp } from '../src/app-state';
import { s } from '../src/theme';
import { Body, Button, Card, Field, Icon, Pill, Row, Screen } from '../src/ui';

export default function SetPin() {
  const router = useRouter();
  const { t, setPin } = useApp();
  const [a, setA] = useState(''); const [b, setB] = useState('');
  return (
    <Screen eyebrow={t.synthetic} title={t.setPin} subtitle={t.pinHint} right={<Pill tone="onInk" icon="lock">{t.discreetTitle}</Pill>}>
      <Card>
        <View style={{ flexDirection: 'row', gap: s.md }}>
          <Field label={t.setPin} keyboardType="number-pad" secureTextEntry value={a} onChangeText={setA} maxLength={6} big placeholder="••••" />
          <Field label={t.confirmPin} keyboardType="number-pad" secureTextEntry value={b} onChangeText={setB} maxLength={6} big placeholder="••••" />
        </View>
        {b.length >= 4 && a !== b ? <Body muted>{t.wrongPin}</Body> : null}
        <Button label={t.save} icon="check" disabled={a.length < 4 || a !== b} onPress={async () => { await setPin(a); router.replace('/(tabs)'); }} />
      </Card>
      <Card tone="clayTint">
        <Row icon="eyeOff" title={t.discreetTitle} sub={t.discreetModeOn} tone="clay" last />
      </Card>
      <View style={{ flexDirection: 'row', alignItems: 'center', gap: s.sm, paddingHorizontal: s.xs }}><Icon name="shield" size={18} /><Body muted>{t.pushTitle}</Body></View>
    </Screen>
  );
}
