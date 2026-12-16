import { useApp } from '../../src/app-state';
import { Body, Card, Screen } from '../../src/ui';

/** Every open loop, as the clinic sees it, in neutral words: when it was raised and by when someone will be in touch. */
export default function Loops() {
  const { t, items } = useApp();
  const loops = items.filter((i) => i.kind === 'loop').sort((a, b) => (a.status === 'open' ? -1 : 1));
  return (
    <Screen title={t.loops}>
      {loops.length === 0 ? <Card><Body muted>{t.nothingToday}</Body></Card> : null}
      {loops.map((l) => (
        <Card key={l.id} tone={l.status === 'closed' ? 'ok' : 'surface'}>
          <Body onDark={l.status === 'closed'}>{l.status === 'open' ? t.clinicWantsToSeeYou : t.closed}</Body>
          <Body onDark={l.status === 'closed'}>{l.date ?? ''}</Body>
        </Card>
      ))}
    </Screen>
  );
}
