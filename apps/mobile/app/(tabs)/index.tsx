import { useEffect } from 'react';
import { ScrollView } from 'react-native';
import { useApp } from '../../src/app-state';
import { Body, Button, Card, Screen } from '../../src/ui';

/** Today: open loops first, then medicine reminders. A dose marked done is queued and sent later (EC-APP-01). */
export default function Today() {
  const { t, items, enqueue, sync, lastSync, online, pendingDevice } = useApp();
  useEffect(() => { void sync(); }, [sync]);
  const loops = items.filter((i) => i.kind === 'loop' && i.status === 'open');
  const medicines = items.filter((i) => i.kind === 'medicine' && i.status === 'active');
  return (
    <Screen title={t.today}>
      <ScrollView contentContainerStyle={{ gap: 12 }}>
        {pendingDevice ? <Card><Body>{t.pendingDevice}</Body></Card> : null}
        {loops.map((l) => <Card key={l.id}><Body>{t.clinicWantsToSeeYou}</Body><Body muted>{l.date ?? ''}</Body></Card>)}
        {medicines.map((m) => (
          <Card key={m.id}>
            <Body>{t.medicines} · {m.ref.slice(0, 6)}</Body>
            <Button label={t.markDone} onPress={() => enqueue('dose', { medicineRef: m.ref, slot: new Date().toISOString().slice(0, 13) })} />
          </Card>
        ))}
        {loops.length + medicines.length === 0 ? <Card><Body muted>{t.nothingToday}</Body></Card> : null}
        <Body muted>{online ? `${t.lastSync}: ${lastSync ? new Date(lastSync).toLocaleString() : '-'}` : `${t.offline}. ${t.savedOffline}`}</Body>
        <Button label={t.sync} tone="quiet" onPress={() => void sync()} />
      </ScrollView>
    </Screen>
  );
}
