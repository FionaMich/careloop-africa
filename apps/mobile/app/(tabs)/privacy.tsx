import { useRouter } from 'expo-router';
import { useEffect, useState } from 'react';
import { api } from '../../src/api';
import { useApp } from '../../src/app-state';
import { dateShort } from '../../src/theme';
import { Button, Card, Pill, Row, Screen, Section } from '../../src/ui';

/** Which phones are signed in, confirm a new one (EC-APP-05), language, hide, and sign out with a wipe (EC-APP-04). */
export default function Privacy() {
  const router = useRouter();
  const { t, token, signOut, lang, setLang, lock } = useApp();
  const [devices, setDevices] = useState<{ id: string; label: string; status: string; role?: string; accessEndsAt?: string | null }[]>([]);
  const reload = () => { if (token) api.devices(token).then(setDevices).catch(() => undefined); };
  useEffect(reload, [token]);
  return (
    <Screen eyebrow={t.synthetic} title={t.privacy} subtitle={t.discreetModeOn} chips={<Pill tone="onInk" icon="lock">{t.discreetTitle}</Pill>}>
      <Section title={t.devices}>
        <Card>
          {devices.length === 0 ? <Row icon="phone" title={t.thisPhone} sub={t.active} last /> : devices.map((d, i) => (
            <Row key={d.id} icon="phone" tone={d.status === 'Active' ? 'ok' : 'clay'} title={d.label} sub={d.role === 'helper' && d.accessEndsAt ? `${t.helperUntil} ${dateShort(d.accessEndsAt.slice(0, 10), lang)}` : d.status === 'Active' ? t.active : t.pending} last={i === devices.length - 1}
              right={d.status === 'PendingConfirmation' && token ? <Button label={t.confirmDevice} tone="quiet" compact onPress={() => api.confirmDevice(token, d.id).then(reload)} /> : <Pill tone={d.status === 'Active' ? 'ok' : 'ochre'} icon={d.status === 'Active' ? 'check' : 'clock'}>{d.status === 'Active' ? t.active : t.pending}</Pill>} />
          ))}
        </Card>
      </Section>
      <Card>
        <Row icon="globe" title={t.language} sub={lang === 'en' ? 'English' : 'Kiswahili'} right={<Button label={lang === 'en' ? 'Kiswahili' : 'English'} tone="quiet" compact onPress={() => setLang(lang === 'en' ? 'sw' : 'en')} />} />
        <Row icon="eyeOff" title={t.hide} sub={t.hideSub} onPress={() => { lock(); router.replace('/lock'); }} />
        <Row icon="shield" title={t.discreetTitle} sub={t.pushTitle} last right={<Pill tone="ok" icon="check">{t.open}</Pill>} />
      </Card>
      <Card>
        <Row icon="logout" tone="urgent" title={t.signOut} sub={t.signOutSub} last right={<Button label={t.signOut.split(' ')[0]} tone="urgent" compact onPress={async () => { await signOut(); router.replace('/sign-in'); }} />} />
      </Card>
    </Screen>
  );
}
