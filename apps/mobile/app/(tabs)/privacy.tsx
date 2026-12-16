import { useRouter } from 'expo-router';
import { useEffect, useState } from 'react';
import { api } from '../../src/api';
import { useApp } from '../../src/app-state';
import { Body, Button, Card, Screen } from '../../src/ui';

/** Which phones are signed in, confirm a new one (EC-APP-05), language, and sign out with a wipe (EC-APP-04). */
export default function Privacy() {
  const router = useRouter();
  const { t, token, signOut, lang, setLang, lock } = useApp();
  const [devices, setDevices] = useState<{ id: string; label: string; status: string }[]>([]);
  useEffect(() => { if (token) api.devices(token).then(setDevices).catch(() => undefined); }, [token]);
  return (
    <Screen title={t.privacy}>
      <Card><Body>{t.discreetModeOn}</Body></Card>
      <Card>
        <Body>{t.devices}</Body>
        {devices.map((d) => (
          <Card key={d.id}>
            <Body>{d.label} · {d.status}</Body>
            {d.status === 'PendingConfirmation' && token ? <Button label={t.confirmDevice} tone="quiet" onPress={() => api.confirmDevice(token, d.id).then(() => api.devices(token).then(setDevices))} /> : null}
          </Card>
        ))}
      </Card>
      <Button label={lang === 'en' ? 'Kiswahili' : 'English'} tone="quiet" onPress={() => setLang(lang === 'en' ? 'sw' : 'en')} />
      <Button label={t.hide} tone="quiet" onPress={() => { lock(); router.replace('/lock'); }} />
      <Button label={t.signOut} tone="urgent" onPress={async () => { await signOut(); router.replace('/sign-in'); }} />
    </Screen>
  );
}
