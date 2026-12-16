import { useState } from 'react';
import { Linking } from 'react-native';
import { useApp } from '../../src/app-state';
import { bandFor } from '../../src/domain/redFlags';
import { Body, Button, Card, Field, Screen } from '../../src/ui';

/** A blood pressure entry. A red flag shows the country's emergency number at once and still queues the reading for the clinic (EC-APP-07). */
export default function Readings() {
  const { t, enqueue, emergency, thresholds } = useApp();
  const [sys, setSys] = useState(''); const [dia, setDia] = useState(''); const [band, setBand] = useState<ReturnType<typeof bandFor> | null>(null);
  async function save() {
    const b = bandFor(Number(sys), Number(dia), thresholds);
    setBand(b);
    if (b === 'impossible') return;
    await enqueue('reading', { code: '85354-9', systolic: Number(sys), diastolic: Number(dia) });
    setSys(''); setDia('');
  }
  return (
    <Screen title={t.readings}>
      {band === 'red-flag' ? (
        <Card tone="urgent">
          <Body onDark>{t.redFlagTitle}</Body>
          <Body onDark>{t.redFlagBody}</Body>
          {emergency.map((n) => <Button key={n} label={`${t.call} ${n}`} tone="quiet" onPress={() => Linking.openURL(`tel:${n}`)} />)}
          <Body onDark>{t.emergencyNotice}</Body>
        </Card>
      ) : null}
      <Card>
        <Body>{t.addReading}</Body>
        <Field label={t.systolic} keyboardType="number-pad" value={sys} onChangeText={setSys} maxLength={3} />
        <Field label={t.diastolic} keyboardType="number-pad" value={dia} onChangeText={setDia} maxLength={3} />
        <Button label={t.save} disabled={!sys || !dia} onPress={save} />
        {band === 'impossible' ? <Body muted>{t.wrongPin}</Body> : band && band !== 'red-flag' ? <Body muted>{t.savedOffline}</Body> : null}
      </Card>
    </Screen>
  );
}
