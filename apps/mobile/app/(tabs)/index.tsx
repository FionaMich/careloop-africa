import { useRouter } from 'expo-router';
import { useEffect } from 'react';
import { View } from 'react-native';
import { useApp } from '../../src/app-state';
import { bandFor } from '../../src/domain/redFlags';
import { dateLong, dateParts, dateShort, s, timeShort } from '../../src/theme';
import { BigNumber, Body, Button, Card, DateTile, Eyebrow, Icon, Pill, Row, Screen, Section, Small, Steps, SyncLine, Title } from '../../src/ui';

/** Today: one thing first (the clinic's open loop), then reminders, the last number and the next appointment. A dose marked done is queued and sent later (EC-APP-01). */
export default function Today() {
  const router = useRouter();
  const { t, lang, items, enqueue, sync, lastSync, online, pendingDevice, readings, doneToday, pendingCount, thresholds } = useApp();
  useEffect(() => { void sync(); }, [sync]);
  const todayIso = new Date().toISOString().slice(0, 10);
  const loops = items.filter((i) => i.kind === 'loop' && i.status === 'open').sort((a, b) => (a.date ?? '').localeCompare(b.date ?? ''));
  const medicines = items.filter((i) => i.kind === 'medicine' && i.status === 'active');
  const visits = items.filter((i) => i.kind === 'visit' && (i.date ?? '') >= todayIso).sort((a, b) => (a.date ?? '').localeCompare(b.date ?? ''));
  const first = loops[0]; const last = readings.at(-1); const next = visits[0];
  const band = last ? bandFor(last.systolic, last.diastolic, thresholds) : null;
  const syncText = online ? (pendingCount === 0 ? `${t.everythingSent}${lastSync ? `, ${timeShort(lastSync, lang)}` : ''}` : `${pendingCount} ${t.itemsWaiting}`) : `${t.offline}. ${pendingCount} ${t.itemsWaiting}`;

  return (
    <Screen eyebrow={`${dateLong(new Date(), lang)} · ${t.synthetic}`} title={t.greeting} subtitle={t.oneThingFirst}
      chips={<><Pill tone="onInk" icon="chat">{loops.length} {t.withClinic}</Pill><Pill tone="onInk" icon="bell">{medicines.length} {t.remindersWord}</Pill></>}>
      {pendingDevice ? <Card tone="clayTint"><Row icon="alert" title={t.pending} sub={t.pendingDevice} tone="clay" last /></Card> : null}

      {first ? (
        <Card accent="clay">
          <Eyebrow>{t.today}</Eyebrow>
          <Title>{t.clinicWantsToSeeYou}</Title>
          <Steps steps={[{ label: t.stepAsked, done: true, when: dateShort(first.date, lang) }, { label: t.stepChose, done: false }, { label: t.stepConfirmed, done: false }]} />
          <Button label={t.chooseDay} icon="calendar" onPress={() => router.push('/(tabs)/visits')} />
        </Card>
      ) : (
        <Card accent="ok"><Row icon="check" title={t.nothingToday} tone="ok" last /></Card>
      )}

      {medicines.length ? (
        <Section title={t.yourReminders}>
          <Card>
            {medicines.map((m, i) => {
              const done = doneToday[m.ref] === todayIso;
              return <Row key={m.id} icon="pill" tone={done ? 'ok' : 'clay'} title={t.reminderTitle} sub={`${t.refillBy} ${dateShort(m.date, lang)}`} last={i === medicines.length - 1}
                below={done ? <Pill tone="ok" icon="check">{t.doneToday}</Pill> : <Button label={t.markDone} tone="clay" compact icon="check" onPress={() => enqueue('dose', { medicineRef: m.ref, slot: new Date().toISOString().slice(0, 13) })} />} />;
            })}
          </Card>
        </Section>
      ) : null}

      <Section title={t.yourNumbers} action={<Button label={t.addReading} tone="ghost" compact icon="plus" onPress={() => router.push('/(tabs)/readings')} />}>
        <Card onPress={() => router.push('/(tabs)/readings')}>
          {last ? (
            <View style={{ flexDirection: 'row', alignItems: 'center', justifyContent: 'space-between', gap: s.md }}>
              <View style={{ gap: 4 }}>
                <Small>{t.lastNumber} · {dateShort(last.at.slice(0, 10), lang)}</Small>
                <BigNumber value={`${last.systolic}/${last.diastolic}`} />
                <Pill tone={band === 'in-range' ? 'ok' : band === 'red-flag' ? 'urgent' : 'ochre'} icon="pulse">{band === 'in-range' ? t.withinTarget : t.aboveTarget}</Pill>
              </View>
              <Icon name="chevron" color="#5A5F78" />
            </View>
          ) : <Row icon="pulse" title={t.noNumbers} last />}
        </Card>
      </Section>

      <Section title={t.nextVisit} action={<Button label={t.seeAll} tone="ghost" compact onPress={() => router.push('/(tabs)/visits')} />}>
        <Card onPress={() => router.push('/(tabs)/visits')}>
          {next ? (
            <View style={{ flexDirection: 'row', alignItems: 'center', gap: s.md }}>
              <DateTile {...dateParts(next.date!, lang)} />
              <View style={{ flex: 1, gap: 4 }}>
                <Body bold>{dateShort(next.date, lang)}</Body>
                <Pill tone={next.status === 'confirmed' ? 'ok' : 'ochre'} icon={next.status === 'confirmed' ? 'check' : 'clock'}>{next.status === 'confirmed' ? t.confirmedByClinic : t.requested}</Pill>
              </View>
              <Icon name="chevron" color="#5A5F78" />
            </View>
          ) : <Row icon="calendar" title={t.noVisits} last />}
        </Card>
      </Section>

      <SyncLine online={online} text={syncText} />
      <Button label={t.sync} tone="quiet" compact onPress={() => void sync()} />
    </Screen>
  );
}
