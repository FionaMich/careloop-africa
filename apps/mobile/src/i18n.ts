/**
 * Every patient-facing string, in English and Kiswahili. Neutral by design: no condition, medicine, clinic type or result
 * is ever named (EC-MSG-01 applies to the app too). The app name and the notification say only "Daily Notes" and "You have an update".
 */
export const strings = {
  en: {
    appName: 'Daily Notes', appTagline: 'Your days, your reminders, your numbers.', synthetic: 'Synthetic data',
    signInTitle: 'Sign in with your phone number', phone: 'Phone number', numberHint: 'Your clinic must already have this number.', sendCode: 'Send me a code',
    codeSent: 'We sent a 6-digit code to your phone by SMS.', code: 'The 6-digit code from the message', verify: 'Continue', changeNumber: 'Change number',
    pendingDevice: 'This phone is waiting to be confirmed by your other phone or your clinic.',
    setPin: 'Choose a 4-digit PIN', confirmPin: 'Type it again', pinHint: 'Only you should know it. The app locks when you put the phone down.', enterPin: 'Enter your PIN', welcomeBack: 'Welcome back', unlock: 'Unlock',
    wrongPin: 'That is not right.', wipedAfterPins: 'Too many tries. Your notes were cleared. Sign in again.',
    today: 'Today', greeting: 'Hello', oneThingFirst: 'One thing first.', medicines: 'Reminders', readings: 'Numbers', visits: 'Your visits', loops: 'With your clinic', privacy: 'Privacy', tabVisits: 'Visits', tabLoops: 'Clinic',
    withClinic: 'with your clinic', remindersWord: 'reminders', nothingToday: 'Nothing waiting for you today.', seeDetails: 'See details', seeAll: 'See all',
    yourReminders: 'Your reminders', reminderTitle: 'Daily reminder', refillBy: 'Refill by', markDone: 'Mark as done', doneToday: 'Done today', takenAt: 'Done',
    yourNumbers: 'Your numbers', lastNumber: 'Last number', noNumbers: 'No numbers yet. Add your first one.', addReading: 'Add a number', addNumberHint: 'Two numbers from your machine, top then bottom.',
    systolic: 'Top number', diastolic: 'Bottom number', save: 'Save', withinTarget: 'Within your target', aboveTarget: 'Higher than your target', earlierNumbers: 'Earlier numbers', looksUnusual: 'That looks unusual. Check and try again.',
    savedOnPhone: 'Saved on this phone', sentToClinic: 'Sent to your clinic', savedOffline: 'Saved on this phone. It will be sent when you are online.',
    nextVisit: 'Next appointment', upcoming: 'Upcoming', earlier: 'Earlier', noVisits: 'No appointments yet.', cantMakeIt: "I can't make it", pickAnotherDay: 'Pick another day',
    requested: 'Requested', requestSaved: 'Request saved. Your clinic will confirm.', confirmedByClinic: 'Confirmed by your clinic',
    clinicWantsToSeeYou: 'Your clinic would like to see you', chooseDay: 'Choose a day', whatHappensNext: 'What happens next', careTeam: 'Your care team', byDate: 'By',
    stepAsked: 'Your clinic asked to see you', stepChose: 'You choose a day', stepConfirmed: 'Your clinic confirms', stepDone: 'Done', open: 'Open', closed: 'Done',
    redFlagTitle: 'Please get help now', redFlagBody: 'This number is very high. Call the emergency number or go to the nearest facility now.', call: 'Call', emergencyNotice: 'Your clinic has been told.',
    everythingSent: 'Everything sent to your clinic', itemsWaiting: 'saved on this phone, will send when online', lastSync: 'Updated', sync: 'Update now', offline: 'Offline',
    discreetTitle: 'Discreet mode', discreetModeOn: 'The app name, icon and notifications never say what this is for.', language: 'Language', hide: 'Hide this screen', hideSub: 'Shows the lock screen at once',
    devices: 'Phones signed in', phonesSub: 'Sign out a phone you no longer use', thisPhone: 'This phone', active: 'Signed in', pending: 'Waiting to be confirmed', confirmDevice: 'Confirm', helperUntil: 'Helper, until',
    signOut: 'Sign out and clear this phone', signOutSub: 'Removes everything saved on this phone', pushTitle: 'You have an update',
  },
  sw: {
    appName: 'Daily Notes', appTagline: 'Siku zako, vikumbusho vyako, nambari zako.', synthetic: 'Data ya mfano',
    signInTitle: 'Ingia kwa nambari yako ya simu', phone: 'Nambari ya simu', numberHint: 'Kliniki yako lazima iwe na nambari hii tayari.', sendCode: 'Nitumie nambari ya siri',
    codeSent: 'Tumetuma nambari ya tarakimu 6 kwa simu yako kwa SMS.', code: 'Nambari ya tarakimu 6 kutoka kwenye ujumbe', verify: 'Endelea', changeNumber: 'Badilisha nambari',
    pendingDevice: 'Simu hii inasubiri kuthibitishwa na simu yako nyingine au kliniki yako.',
    setPin: 'Chagua PIN ya tarakimu 4', confirmPin: 'Andika tena', pinHint: 'Wewe tu unapaswa kuijua. Programu hufunga unapoweka simu chini.', enterPin: 'Weka PIN yako', welcomeBack: 'Karibu tena', unlock: 'Fungua',
    wrongPin: 'Si sahihi.', wipedAfterPins: 'Majaribio mengi mno. Maelezo yako yamefutwa. Ingia tena.',
    today: 'Leo', greeting: 'Habari', oneThingFirst: 'Jambo moja kwanza.', medicines: 'Vikumbusho', readings: 'Nambari', visits: 'Miadi', loops: 'Na kliniki yako', privacy: 'Faragha', tabVisits: 'Miadi', tabLoops: 'Kliniki',
    withClinic: 'na kliniki yako', remindersWord: 'vikumbusho', nothingToday: 'Hakuna kinachokusubiri leo.', seeDetails: 'Ona maelezo', seeAll: 'Ona zote',
    yourReminders: 'Vikumbusho vyako', reminderTitle: 'Kikumbusho cha kila siku', refillBy: 'Jaza tena kufikia', markDone: 'Weka alama imefanyika', doneToday: 'Imefanyika leo', takenAt: 'Imefanyika',
    yourNumbers: 'Nambari zako', lastNumber: 'Nambari ya mwisho', noNumbers: 'Bado hakuna nambari. Ongeza ya kwanza.', addReading: 'Ongeza nambari', addNumberHint: 'Nambari mbili kutoka kwenye mashine yako, ya juu kisha ya chini.',
    systolic: 'Nambari ya juu', diastolic: 'Nambari ya chini', save: 'Hifadhi', withinTarget: 'Ndani ya lengo lako', aboveTarget: 'Juu ya lengo lako', earlierNumbers: 'Nambari za awali', looksUnusual: 'Hiyo inaonekana si ya kawaida. Angalia na ujaribu tena.',
    savedOnPhone: 'Imehifadhiwa kwenye simu hii', sentToClinic: 'Imetumwa kwa kliniki yako', savedOffline: 'Imehifadhiwa kwenye simu hii. Itatumwa ukiwa mtandaoni.',
    nextVisit: 'Miadi ijayo', upcoming: 'Zijazo', earlier: 'Za awali', noVisits: 'Bado hakuna miadi.', cantMakeIt: 'Siwezi kufika', pickAnotherDay: 'Chagua siku nyingine',
    requested: 'Imeombwa', requestSaved: 'Ombi limehifadhiwa. Kliniki yako itathibitisha.', confirmedByClinic: 'Imethibitishwa na kliniki yako',
    clinicWantsToSeeYou: 'Kliniki yako ingependa kukuona', chooseDay: 'Chagua siku', whatHappensNext: 'Kinachofuata', careTeam: 'Timu yako ya huduma', byDate: 'Kufikia',
    stepAsked: 'Kliniki yako imeomba kukuona', stepChose: 'Unachagua siku', stepConfirmed: 'Kliniki yako inathibitisha', stepDone: 'Imekamilika', open: 'Wazi', closed: 'Imekamilika',
    redFlagTitle: 'Tafadhali pata msaada sasa', redFlagBody: 'Nambari hii iko juu sana. Piga nambari ya dharura au nenda kituo cha karibu sasa.', call: 'Piga', emergencyNotice: 'Kliniki yako imearifiwa.',
    everythingSent: 'Kila kitu kimetumwa kwa kliniki yako', itemsWaiting: 'zimehifadhiwa kwenye simu hii, zitatumwa ukiwa mtandaoni', lastSync: 'Imesasishwa', sync: 'Sasisha sasa', offline: 'Nje ya mtandao',
    discreetTitle: 'Hali ya siri', discreetModeOn: 'Jina la programu, ikoni na arifa hazisemi kamwe hii ni ya nini.', language: 'Lugha', hide: 'Ficha skrini hii', hideSub: 'Inaonyesha skrini ya kufunga mara moja',
    devices: 'Simu zilizoingia', phonesSub: 'Ondoa simu usiyoitumia tena', thisPhone: 'Simu hii', active: 'Imeingia', pending: 'Inasubiri kuthibitishwa', confirmDevice: 'Thibitisha', helperUntil: 'Msaidizi, hadi',
    signOut: 'Ondoka na ufute simu hii', signOutSub: 'Inafuta kila kitu kilichohifadhiwa kwenye simu hii', pushTitle: 'Una taarifa mpya',
  },
} as const;

export type Lang = keyof typeof strings;
export type Strings = Record<keyof typeof strings.en, string>;

/** Words that must never appear in any string the app shows: the same rule the SMS templates follow. */
export const FORBIDDEN = ['hiv', 'arv', 'viral', 'ukimwi', 'pressure', 'shinikizo', 'diabetes', 'kisukari', 'insulin', 'ccc', 'tb', 'kifua kikuu', 'positive', 'result'];
