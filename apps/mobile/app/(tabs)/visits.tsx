import { useState } from 'react';
import { Pressable, View } from 'react-native';
import { useApp } from '../../src/app-state';
import { c, dateParts, dateShort, r, s } from '../../src/theme';
import { Body, Button, Card, DateTile, Pill, Row, Screen, Section, Small } from '../../src/ui';

/** Appointments. A reschedule is a request until the clinic confirms; it is never shown as booked while offline (EC-APP-08). */
export default function Visits() {
  const { t, lang, items, enqueue } = useApp();
  const todayIso = new Date().toISOString().slice(0, 10);
  const visits = items.filter((i) => i.kind === 'visit').sort((a, b) => (a.date ?? '').localeCompare(b.date ?? ''));
  const upcoming = visits.filter((v) => (v.date ?? '') >= todayIso); const past = visits.filter((v) => (v.date ?? '') < todayIso).reverse();
  const [picking, setPicking] = useState<string | null>(null);
  const [requested, setRequested] = useState<Record<string, string>>({});
  // The next three weekdays; the clinic's real open days come with the market pack later.
  const days: string[] = []; { const d = new Date(); while (days.length < 3) { d.setDate(d.getDate() + 1); if (d.getDay() !== 0 && d.getDay() !== 6) days.push(d.toISOString().slice(0, 10)); } }

  return (
    <Screen eyebrow={t.synthetic} title={t.visits} chips={<><Pill tone="onInk" icon="calendar">{upcoming.length} {t.upcoming.toLowerCase()}</Pill><Pill tone="onInk" icon="clock">{past.length} {t.earlier.toLowerCase()}</Pill></>}>
      {visits.length === 0 ? <Card><Row icon="calendar" title={t.noVisits} last /></Card> : null}
      {upcoming.length ? (
        <Section title={t.upcoming}>
          {upcoming.map((v, i) => {
            const req = requested[v.ref];
            return (
              <Card key={v.id} accent={i === 0 ? 'clay' : undefined}>
                <View style={{ flexDirection: 'row', alignItems: 'center', gap: s.md }}>
                  <DateTile {...dateParts(v.date!, lang)} tone={i === 0 ? 'clay' : 'paper'} />
                  <View style={{ flex: 1, gap: 4 }}>
                    <Body bold>{dateShort(v.date, lang)}</Body>
                    {req ? <Pill tone="ochre" icon="clock">{t.requested}: {dateShort(req, lang)}</Pill>
                      : <Pill tone={v.status === 'confirmed' ? 'ok' : 'ochre'} icon={v.status === 'confirmed' ? 'check' : 'clock'}>{v.status === 'confirmed' ? t.confirmedByClinic : t.requested}</Pill>}
                  </View>
                </View>
                {req ? <Small>{t.requestSaved}</Small> : picking === v.ref ? (
                  <View style={{ gap: s.sm }}>
                    <Small>{t.pickAnotherDay}</Small>
                    <View style={{ flexDirection: 'row', gap: s.sm }}>
                      {days.map((d) => {
                        const p = dateParts(d, lang);
                        return (
                          <Pressable key={d} accessibilityRole="button" accessibilityLabel={dateShort(d, lang)} onPress={async () => { await enqueue('reschedule', { visitRef: v.ref, day: d }); setRequested((x) => ({ ...x, [v.ref]: d })); setPicking(null); }}
                            style={({ pressed }) => ({ flex: 1, alignItems: 'center', paddingVertical: s.sm, borderRadius: r.tile, borderWidth: 1.5, borderColor: c.lineStrong, backgroundColor: pressed ? c.clayTint : c.surface, opacity: pressed ? 0.9 : 1 })}>
                            <DateTile {...p} tone="paper" />
                          </Pressable>
                        );
                      })}
                    </View>
                  </View>
                ) : <Button label={t.cantMakeIt} tone="quiet" compact icon="calendar" onPress={() => setPicking(v.ref)} />}
              </Card>
            );
          })}
        </Section>
      ) : null}
      {past.length ? (
        <Section title={t.earlier}>
          <Card>{past.map((v, i) => <Row key={v.id} icon="check" tone="ok" title={dateShort(v.date, lang)} sub={t.closed} last={i === past.length - 1} />)}</Card>
        </Section>
      ) : null}
    </Screen>
  );
}
