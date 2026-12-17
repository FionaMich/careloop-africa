import { useState } from 'react';
import { Linking, View } from 'react-native';
import { useApp } from '../../src/app-state';
import { bandFor } from '../../src/domain/redFlags';
import { dateShort, s, timeShort } from '../../src/theme';
import { BigNumber, Body, Button, Card, Field, Icon, Pill, Row, Screen, Section, Small, Title } from '../../src/ui';

/** Numbers: the last one set big against the clinician's target, two big boxes to add one, earlier ones below. A red flag shows the country's emergency number at once and still queues the number for the clinic (EC-APP-07). */
export default function Readings() {
  const { t, lang, enqueue, emergency, thresholds, readings } = useApp();
  const [sys, setSys] = useState(''); const [dia, setDia] = useState(''); const [band, setBand] = useState<ReturnType<typeof bandFor> | null>(null);
  const last = readings.at(-1);
  const lastBand = last ? bandFor(last.systolic, last.diastolic, thresholds) : null;
  async function save() {
    const b = bandFor(Number(sys), Number(dia), thresholds);
    setBand(b);
    if (b === 'impossible') return;
    await enqueue('reading', { code: '85354-9', systolic: Number(sys), diastolic: Number(dia) });
    setSys(''); setDia('');
  }
  const tone = (b: ReturnType<typeof bandFor> | null) => (b === 'in-range' ? 'ok' : b === 'red-flag' ? 'urgent' : 'ochre');
  return (
    <Screen eyebrow={t.synthetic} title={t.yourNumbers} subtitle={t.addNumberHint} chips={<Pill tone="onInk" icon="pulse">{readings.length} {t.earlierNumbers.toLowerCase()}</Pill>}>
      {band === 'red-flag' ? (
        <Card tone="urgent">
          <View style={{ flexDirection: 'row', alignItems: 'center', gap: s.sm }}><Icon name="alert" color="#fff" /><Title onDark>{t.redFlagTitle}</Title></View>
          <Body onDark>{t.redFlagBody}</Body>
          {emergency.map((n) => <Button key={n} label={`${t.call} ${n}`} icon="phone" tone="onInk" onPress={() => Linking.openURL(`tel:${n}`)} />)}
          <Small onDark>{t.emergencyNotice}</Small>
        </Card>
      ) : null}

      {last ? (
        <Card accent={tone(lastBand) === 'ok' ? 'ok' : 'ochre'}>
          <Small>{t.lastNumber} · {dateShort(last.at.slice(0, 10), lang)}, {timeShort(last.at, lang)}</Small>
          <BigNumber value={`${last.systolic}/${last.diastolic}`} />
          <View style={{ flexDirection: 'row', gap: s.sm, flexWrap: 'wrap' }}>
            <Pill tone={tone(lastBand)} icon="pulse">{lastBand === 'in-range' ? t.withinTarget : t.aboveTarget}</Pill>
            <Pill tone={last.sent ? 'ok' : 'neutral'} icon={last.sent ? 'check' : 'clock'}>{last.sent ? t.sentToClinic : t.savedOnPhone}</Pill>
          </View>
        </Card>
      ) : null}

      <Section title={t.addReading}>
        <Card>
          <View style={{ flexDirection: 'row', gap: s.md }}>
            <Field label={t.systolic} keyboardType="number-pad" value={sys} onChangeText={setSys} maxLength={3} big placeholder="120" />
            <Field label={t.diastolic} keyboardType="number-pad" value={dia} onChangeText={setDia} maxLength={3} big placeholder="80" />
          </View>
          <Button label={t.save} icon="check" disabled={!sys || !dia} onPress={save} />
          {band === 'impossible' ? <Small tone="urgent">{t.looksUnusual}</Small> : band && band !== 'red-flag' ? <Pill tone="ok" icon="check">{t.savedOnPhone}</Pill> : null}
        </Card>
      </Section>

      {readings.length > 1 ? (
        <Section title={t.earlierNumbers}>
          <Card>
            {[...readings].reverse().slice(1).map((x, i, arr) => {
              const b = bandFor(x.systolic, x.diastolic, thresholds);
              return <Row key={x.clientId} icon="pulse" tone={tone(b) === 'ok' ? 'ok' : tone(b) === 'urgent' ? 'urgent' : 'clay'} title={`${x.systolic}/${x.diastolic}`} sub={`${dateShort(x.at.slice(0, 10), lang)}, ${timeShort(x.at, lang)} · ${x.sent ? t.sentToClinic : t.savedOnPhone}`} last={i === arr.length - 1} />;
            })}
          </Card>
        </Section>
      ) : null}
    </Screen>
  );
}
