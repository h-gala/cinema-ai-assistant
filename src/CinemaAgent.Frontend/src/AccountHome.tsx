import { useState, type FormEvent, type ReactNode } from 'react';
import { ApiError, errorText, saveProfile, type Account, type ProfileData } from './api';
import { Brand } from './Brand';
import { Groups } from './Groups';
import styles from './Cinema.module.css';
import forms from './Account.module.css';

export type AccountTab = 'profile' | 'groups';

type Props = {
  account: Account;
  initialTab: AccountTab;
  themeToggle: ReactNode;
  onProfileSaved: (profile: ProfileData) => void;
  onStartChat: (groupId: string | null) => Promise<void>;
  onSignOut: () => Promise<void>;
  onExpired: () => void;
};

export function AccountHome({ account, initialTab, themeToggle, onProfileSaved, onStartChat, onSignOut, onExpired }: Props) {
  const [tab, setTab] = useState(initialTab);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  function report(failure: unknown) {
    if (failure instanceof ApiError && failure.status === 401) onExpired();
    else setError(errorText(failure));
  }

  async function run(action: () => Promise<void>) {
    if (busy) return;
    setBusy(true);
    setError(null);
    try { await action(); }
    catch (failure) { report(failure); }
    finally { setBusy(false); }
  }

  return (
    <div className={styles.chatPage}>
      <header className={styles.chatHeader}>
        <Brand />
        <div className={styles.actions}>{themeToggle}<button type="button" className={forms.secondary} disabled={busy}
          onClick={() => void run(onSignOut)}>Wyloguj się</button></div>
      </header>
      <main className={forms.accountMain}>
        <div className={forms.accountIntro}>
          <div>
            <p className={forms.email}>{account.email}</p>
            <h1>{account.profile ? <>Cześć, <em>{account.profile.name}</em></> : 'Uzupełnij swój profil'}</h1>
          </div>
          {account.profile && <button className={forms.primary} type="button" disabled={busy}
            onClick={() => void run(() => onStartChat(null))}>Rozmowa osobista</button>}
        </div>
        {account.profile && <nav className={forms.segments} aria-label="Panel konta">
          <button type="button" aria-pressed={tab === 'profile'} disabled={busy}
            onClick={() => { setTab('profile'); setError(null); }}>Mój profil</button>
          <button type="button" aria-pressed={tab === 'groups'} disabled={busy}
            onClick={() => { setTab('groups'); setError(null); }}>Moje grupy</button>
        </nav>}
        {error && <p className={forms.alert} role="alert">{error}</p>}
        {tab === 'groups' && account.profile ? (
          <Groups onExpired={onExpired} onStartChat={id => run(() => onStartChat(id))} chatBusy={busy} />
        ) : (
          <section className={forms.panel} aria-label="Preferencje filmowe">
            {account.profile && <h2>Preferencje filmowe</h2>}
            <ProfileEditor profile={account.profile} onSaved={profile => { setError(null); onProfileSaved(profile); }}
              onFailure={report} disabled={busy} />
          </section>
        )}
      </main>
    </div>
  );
}

const today = () => new Intl.DateTimeFormat('sv-SE', { timeZone: 'Europe/Warsaw',
  year: 'numeric', month: '2-digit', day: '2-digit' }).format(new Date());

function ProfileEditor({ profile, onSaved, onFailure, disabled }: {
  profile: ProfileData | null;
  onSaved: (profile: ProfileData) => void;
  onFailure: (failure: unknown) => void;
  disabled: boolean;
}) {
  const [saving, setSaving] = useState(false);
  const [saved, setSaved] = useState(false);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (saving) return;
    const data = new FormData(event.currentTarget);
    const value = (key: string) => String(data.get(key) ?? '').trim();
    const genres = (key: string) => value(key).split(',').map(part => part.trim()).filter(Boolean);
    setSaving(true);
    setSaved(false);
    try {
      onSaved(await saveProfile({
        name: value('name'), birthDate: value('birthDate'), city: value('city'),
        liked: genres('liked'), excluded: genres('excluded'), subtitlesOnly: data.has('subtitlesOnly'),
        network: value('network') || null, preferredTime: value('preferredTime'), description: value('description'),
      }));
      setSaved(true);
    } catch (failure) { onFailure(failure); }
    finally { setSaving(false); }
  }

  return (
    <form className={forms.stack} onSubmit={submit} onChange={() => setSaved(false)}>
      <fieldset className={forms.fields} disabled={disabled || saving} aria-label="Dane profilu">
        <label>Imię<input name="name" autoComplete="given-name" defaultValue={profile?.name} maxLength={80} required /></label>
        <label>Data urodzenia<input name="birthDate" type="date" autoComplete="bday" max={today()}
          defaultValue={profile?.birthDate} required /></label>
        <label>Miasto<input name="city" autoComplete="address-level2" defaultValue={profile?.city} maxLength={80} /></label>
        <label>Preferowana pora<select name="preferredTime" defaultValue={profile?.preferredTime || 'evening'}>
          <option value="morning">Rano</option><option value="afternoon">Po południu</option>
          <option value="evening">Wieczorem</option>
          {profile?.preferredTime && !['morning', 'afternoon', 'evening'].includes(profile.preferredTime) &&
            <option value={profile.preferredTime}>{profile.preferredTime}</option>}
        </select></label>
        <label>Lubiane gatunki<input name="liked" defaultValue={profile?.liked.join(', ')} maxLength={300} placeholder="np. Sci-Fi, Komedia" /></label>
        <label>Wykluczone gatunki<input name="excluded" defaultValue={profile?.excluded.join(', ')} maxLength={300} placeholder="np. Horror" /></label>
        <label>Ulubiona sieć kin<input name="network" list="cinema-networks" defaultValue={profile?.network ?? ''} maxLength={80} /></label>
        <datalist id="cinema-networks"><option value="Cinema City" /><option value="Helios" /><option value="Multikino" /></datalist>
        <label className={forms.checkbox}><input type="checkbox" name="subtitlesOnly" defaultChecked={profile?.subtitlesOnly} />Tylko seanse z napisami</label>
        <label className={forms.wide}>Dodatkowe preferencje<textarea name="description" rows={3}
          defaultValue={profile?.description} maxLength={1000} /></label>
      </fieldset>
      <div className={forms.buttonRow}>
        <button className={forms.primary} type="submit" disabled={disabled || saving}>{saving ? 'Zapisuję…' : 'Zapisz profil'}</button>
        {saved && <p className={forms.hint} role="status">Profil zapisany.</p>}
      </div>
    </form>
  );
}
