/**
 * Every patient-facing string, in English and Kiswahili. Neutral by design: no condition, medicine, clinic type or result
 * is ever named (EC-MSG-01 applies to the app too). The app name and the notification say only "Daily Notes" and "You have an update".
 */
export const strings = {
  en: {
    appName: 'Daily Notes', signInTitle: 'Sign in with your phone number', phone: 'Phone number', sendCode: 'Send me a code', code: 'The 6-digit code from the message', verify: 'Continue',
    pendingDevice: 'This phone is waiting to be confirmed by your other phone or your clinic.', setPin: 'Choose a 4-digit PIN', confirmPin: 'Type it again', enterPin: 'Enter your PIN', wrongPin: 'That is not right.', wipedAfterPins: 'Too many tries. Your notes were cleared. Sign in again.',
    today: 'Today', medicines: 'Reminders', readings: 'Numbers', visits: 'Appointments', loops: 'With your clinic', privacy: 'Privacy',
    nothingToday: 'Nothing waiting for you today.', takenAt: 'Done', markDone: 'Mark as done', addReading: 'Add a number', systolic: 'Top number', diastolic: 'Bottom number', save: 'Save',
    savedOffline: 'Saved on this phone. It will be sent when you are online.', requestSaved: 'Request saved. Your clinic will confirm.', confirmedByClinic: 'Confirmed by your clinic',
    redFlagTitle: 'Please get help now', redFlagBody: 'This number is very high. Call the emergency number or go to the nearest facility now.', call: 'Call', emergencyNotice: 'Your clinic has been told.',
    clinicWantsToSeeYou: 'Your clinic would like to see you', chooseDay: 'Choose a day', open: 'Open', closed: 'Done', hide: 'Hide', signOut: 'Sign out and clear this phone', devices: 'Phones signed in', confirmDevice: 'Confirm', pushTitle: 'You have an update',
    discreetModeOn: 'Discreet mode is on: the app name, icon and notifications never say what this is for.', lastSync: 'Last updated', sync: 'Update now', offline: 'Offline',
  },
  sw: {
    appName: 'Daily Notes', signInTitle: 'Ingia kwa nambari yako ya simu', phone: 'Nambari ya simu', sendCode: 'Nitumie nambari ya siri', code: 'Nambari ya tarakimu 6 kutoka kwenye ujumbe', verify: 'Endelea',
    pendingDevice: 'Simu hii inasubiri kuthibitishwa na simu yako nyingine au kliniki yako.', setPin: 'Chagua PIN ya tarakimu 4', confirmPin: 'Andika tena', enterPin: 'Weka PIN yako', wrongPin: 'Si sahihi.', wipedAfterPins: 'Majaribio mengi mno. Maelezo yako yamefutwa. Ingia tena.',
    today: 'Leo', medicines: 'Vikumbusho', readings: 'Nambari', visits: 'Miadi', loops: 'Na kliniki yako', privacy: 'Faragha',
    nothingToday: 'Hakuna kinachokusubiri leo.', takenAt: 'Imefanyika', markDone: 'Weka alama imefanyika', addReading: 'Ongeza nambari', systolic: 'Nambari ya juu', diastolic: 'Nambari ya chini', save: 'Hifadhi',
    savedOffline: 'Imehifadhiwa kwenye simu hii. Itatumwa ukiwa mtandaoni.', requestSaved: 'Ombi limehifadhiwa. Kliniki yako itathibitisha.', confirmedByClinic: 'Imethibitishwa na kliniki yako',
    redFlagTitle: 'Tafadhali pata msaada sasa', redFlagBody: 'Nambari hii iko juu sana. Piga nambari ya dharura au nenda kituo cha karibu sasa.', call: 'Piga', emergencyNotice: 'Kliniki yako imearifiwa.',
    clinicWantsToSeeYou: 'Kliniki yako ingependa kukuona', chooseDay: 'Chagua siku', open: 'Wazi', closed: 'Imekamilika', hide: 'Ficha', signOut: 'Ondoka na ufute simu hii', devices: 'Simu zilizoingia', confirmDevice: 'Thibitisha', pushTitle: 'Una taarifa mpya',
    discreetModeOn: 'Hali ya siri imewashwa: jina la programu, ikoni na arifa hazisemi kamwe hii ni ya nini.', lastSync: 'Imesasishwa mwisho', sync: 'Sasisha sasa', offline: 'Nje ya mtandao',
  },
} as const;

export type Lang = keyof typeof strings;
export type Strings = Record<keyof typeof strings.en, string>;

/** Words that must never appear in any string the app shows: the same rule the SMS templates follow. */
export const FORBIDDEN = ['hiv', 'arv', 'viral', 'ukimwi', 'pressure', 'shinikizo', 'diabetes', 'kisukari', 'insulin', 'ccc', 'tb', 'kifua kikuu', 'positive', 'result'];
