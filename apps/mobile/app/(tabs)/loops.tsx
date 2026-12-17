import { useRouter } from 'expo-router';
import { useApp } from '../../src/app-state';
import { dateShort } from '../../src/theme';
import { Button, Card, Eyebrow, Pill, Row, Screen, Section, Small, Steps, Title } from '../../src/ui';

/** Every open loop as the clinic sees it, in neutral words, with the step tracker: what has happened and what comes next. */
export default function Loops() {
  const router = useRouter();
  const { t, lang, items } = useApp();
  const open = items.filter((i) => i.kind === 'loop' && i.status === 'open').sort((a, b) => (a.date ?? '').localeCompare(b.date ?? ''));
  const closed = items.filter((i) => i.kind === 'loop' && i.status !== 'open');
  return (
    <Screen eyebrow={t.synthetic} title={t.loops} subtitle={t.careTeam} chips={<><Pill tone="onInk" icon="chat">{open.length} {t.open.toLowerCase()}</Pill><Pill tone="onInk" icon="check">{closed.length} {t.closed.toLowerCase()}</Pill></>}>
      {open.length === 0 && closed.length === 0 ? <Card><Row icon="check" tone="ok" title={t.nothingToday} last /></Card> : null}
      {open.map((l, i) => (
        <Card key={l.id} accent={i === 0 ? 'clay' : 'ochre'}>
          <Eyebrow>{t.byDate} {dateShort(l.date, lang)}</Eyebrow>
          <Title>{t.clinicWantsToSeeYou}</Title>
          <Small>{t.whatHappensNext}</Small>
          <Steps steps={[{ label: t.stepAsked, done: true }, { label: t.stepChose, done: false }, { label: t.stepConfirmed, done: false }, { label: t.stepDone, done: false }]} />
          <Button label={t.chooseDay} icon="calendar" tone={i === 0 ? 'clay' : 'quiet'} onPress={() => router.push('/(tabs)/visits')} />
        </Card>
      ))}
      {closed.length ? (
        <Section title={t.closed}>
          <Card>{closed.map((l, i) => <Row key={l.id} icon="check" tone="ok" title={t.closed} sub={dateShort(l.updatedAt.slice(0, 10), lang)} last={i === closed.length - 1} />)}</Card>
        </Section>
      ) : null}
    </Screen>
  );
}
