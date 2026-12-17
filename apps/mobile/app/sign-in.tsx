import { useRouter } from 'expo-router';
import { useState } from 'react';
import { View } from 'react-native';
import { api } from '../src/api';
import { useApp } from '../src/app-state';
import { s } from '../src/theme';
import { Body, Button, Card, Field, Icon, Pill, Row, Screen, Small } from '../src/ui';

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
    <Screen eyebrow={t.synthetic} title={t.appName} subtitle={t.appTagline} right={<Pill tone="onInk" icon="lock">{t.discreetTitle}</Pill>}>
      <Card>
        <View style={{ flexDirection: 'row', alignItems: 'center', gap: s.sm }}><Icon name="phone" /><Body bold>{t.signInTitle}</Body></View>
        {!sent ? (
          <>
            <Field label={t.phone} hint={t.numberHint} keyboardType="phone-pad" value={phone} onChangeText={setPhone} autoComplete="tel" placeholder="07..." />
            <Button label={t.sendCode} icon="sms" onPress={send} disabled={phone.trim().length < 9} />
          </>
        ) : (
          <>
            <Pill tone="ok" icon="check">{t.codeSent}</Pill>
            <Field label={t.code} keyboardType="number-pad" value={code} onChangeText={setCode} maxLength={6} big placeholder="••••••" />
            <Button label={t.verify} icon="arrow" onPress={verify} disabled={code.trim().length !== 6} />
            <Button label={t.changeNumber} tone="ghost" compact onPress={() => { setSent(false); setCode(''); }} />
          </>
        )}
        {error ? <Small tone="urgent">{error}</Small> : null}
      </Card>
      <Card>
        <Row icon="globe" title={t.language} sub={lang === 'en' ? 'English' : 'Kiswahili'} right={<Button label={lang === 'en' ? 'Kiswahili' : 'English'} tone="quiet" compact onPress={() => setLang(lang === 'en' ? 'sw' : 'en')} />} last />
      </Card>
      <Card tone="clayTint">
        <Row icon="shield" title={t.discreetTitle} sub={t.discreetModeOn} tone="clay" last />
      </Card>
    </Screen>
  );
}
