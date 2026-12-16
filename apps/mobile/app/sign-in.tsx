import { useRouter } from 'expo-router';
import { useState } from 'react';
import { api } from '../src/api';
import { useApp } from '../src/app-state';
import { Body, Button, Card, Field, Screen } from '../src/ui';

/** Sign in by SMS code. The number goes to the server once and is not kept on the phone. */
export default function SignIn() {
  const router = useRouter();
  const { t, signIn, lang, setLang } = useApp();
  const [phone, setPhone] = useState('');
  const [code, setCode] = useState('');
  const [sent, setSent] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function send() { setError(null); try { await api.start(phone.trim()); setSent(true); } catch { setError(t.offline); } }
  async function verify() {
    setError(null);
    try {
      const r = await api.verify(phone.trim(), code.trim(), 'Android phone');
      await signIn(r.token, r.status, r.emergency);
      router.replace('/set-pin');
    } catch { setError(t.wrongPin); }
  }

  return (
    <Screen title={t.appName}>
      <Card>
        <Body>{t.signInTitle}</Body>
        <Field label={t.phone} keyboardType="phone-pad" value={phone} onChangeText={setPhone} autoComplete="tel" />
        {!sent ? <Button label={t.sendCode} onPress={send} disabled={phone.trim().length < 9} /> : (
          <>
            <Field label={t.code} keyboardType="number-pad" value={code} onChangeText={setCode} maxLength={6} />
            <Button label={t.verify} onPress={verify} disabled={code.trim().length !== 6} />
          </>
        )}
        {error ? <Body muted>{error}</Body> : null}
      </Card>
      <Button label={lang === 'en' ? 'Kiswahili' : 'English'} tone="quiet" onPress={() => setLang(lang === 'en' ? 'sw' : 'en')} />
    </Screen>
  );
}
