import { useApp } from '../../src/app-state';
import { Body, Button, Card, Screen } from '../../src/ui';

/** Appointments. A reschedule is a request until the clinic confirms; it is never shown as booked while offline (EC-APP-08). */
export default function Visits() {
  const { t, items, enqueue } = useApp();
  const visits = items.filter((i) => i.kind === 'visit');
  const nextWeekday = (() => { const d = new Date(); do d.setDate(d.getDate() + 1); while (d.getDay() === 0 || d.getDay() === 6); return d.toISOString().slice(0, 10); })();
  return (
    <Screen title={t.visits}>
      {visits.length === 0 ? <Card><Body muted>{t.nothingToday}</Body></Card> : null}
      {visits.map((v) => (
        <Card key={v.id}>
          <Body>{v.date ?? ''}</Body>
          <Body muted>{v.status === 'confirmed' ? t.confirmedByClinic : t.requestSaved}</Body>
          <Button label={`${t.chooseDay}: ${nextWeekday}`} tone="quiet" onPress={() => enqueue('reschedule', { visitRef: v.ref, day: nextWeekday })} />
        </Card>
      ))}
    </Screen>
  );
}
