import { useCallback, useEffect, useLayoutEffect, useState, type FormEvent } from 'react';
import { ApiError, authenticate, errorText, getAccount, getProfiles, signOut, startAccountChat, startSession,
  type Account, type Profile } from './api';
import { AccountHome, type AccountTab } from './AccountHome';
import { Brand } from './Brand';
import { Chat } from './Chat';
import { ThemeToggle, type Theme } from './ThemeToggle';
import styles from './Cinema.module.css';
import forms from './Account.module.css';

type EntryMode = 'login' | 'register' | 'demo';
type Selection = { profile: Profile; id: string };
const themeKey = 'cinema-agent-theme';

function initialTheme(): Theme {
  try { return localStorage.getItem(themeKey) === 'light' ? 'light' : 'dark'; }
  catch { return 'dark'; }
}

export function App() {
  const [theme, setTheme] = useState(initialTheme);
  const [account, setAccount] = useState<Account | null>(null);
  const [selection, setSelection] = useState<Selection | null>(null);
  const [loading, setLoading] = useState(true);
  const [notice, setNotice] = useState<string | null>(null);
  const [entryMode, setEntryMode] = useState<EntryMode>('login');
  const [accountTab, setAccountTab] = useState<AccountTab>('profile');

  useLayoutEffect(() => {
    document.documentElement.dataset.theme = theme;
    try { localStorage.setItem(themeKey, theme); } catch { /* Ustawienie działa także bez pamięci przeglądarki. */ }
  }, [theme]);

  useEffect(() => {
    const request = new AbortController();
    getAccount(request.signal).then(result => {
      if (!request.signal.aborted) setAccount(result);
    }).catch((failure: unknown) => {
      if (!request.signal.aborted && !(failure instanceof ApiError && failure.status === 401)) {
        setNotice(errorText(failure));
      }
    }).finally(() => { if (!request.signal.aborted) setLoading(false); });
    return () => request.abort();
  }, []);

  const themeToggle = <ThemeToggle theme={theme} onToggle={() => setTheme(value => value === 'dark' ? 'light' : 'dark')} />;

  const expire = useCallback(() => {
    setSelection(null);
    setAccount(null);
    setEntryMode('login');
    setNotice('Sesja konta wygasła. Zaloguj się ponownie.');
  }, []);

  if (selection) {
    return <Chat key={selection.id} sessionId={selection.id} profile={selection.profile}
      isAccount={account !== null} themeToggle={themeToggle} onAccountExpired={expire} onExit={() => setSelection(null)} />;
  }

  if (account) {
    return <AccountHome key={account.email} account={account} initialTab={accountTab} themeToggle={themeToggle} onExpired={expire}
      onProfileSaved={profile => setAccount({ ...account, profile })}
      onSignOut={async () => { await signOut(); setAccount(null); setEntryMode('login'); setNotice(null); }}
      onStartChat={async groupId => {
        const { sessionId, profile } = await startAccountChat(groupId);
        setAccountTab(groupId ? 'groups' : 'profile');
        setSelection({ id: sessionId, profile });
      }} />;
  }

  return (
    <div className={styles.loginPage}>
      <header className={styles.loginHeader}><Brand />{themeToggle}</header>
      <main className={styles.loginMain}>
        <section className={styles.loginIntro} aria-labelledby="welcome-title">
          <div className={styles.spotlight} aria-hidden="true" />
          <h1 id="welcome-title">Na co dziś<br />do <em>kina?</em></h1>
          <p>Znajdź film i seans na własny wieczór albo wspólne wyjście do kina.</p>
        </section>
        <section className={styles.profilePanel} aria-label="Dostęp do aplikacji">
          {loading ? <p role="status">Sprawdzam sesję…</p> : (
            <Entry initialMode={entryMode} notice={notice}
              onAuthenticated={result => { setAccount(result); setAccountTab('profile'); setNotice(null); }}
              onDemo={result => { setEntryMode('demo'); setSelection(result); }} />
          )}
        </section>
      </main>
    </div>
  );
}

function Entry({ onAuthenticated, onDemo, notice, initialMode }: {
  onAuthenticated: (account: Account) => void; onDemo: (selection: Selection) => void; notice: string | null;
  initialMode: EntryMode;
}) {
  const [mode, setMode] = useState(initialMode);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (busy || mode === 'demo') return;
    const data = new FormData(event.currentTarget);
    setBusy(true);
    setError(null);
    try { onAuthenticated(await authenticate(mode, String(data.get('email')), String(data.get('password')))); }
    catch (failure) { setError(errorText(failure)); }
    finally { setBusy(false); }
  }

  const options = [['login', 'Zaloguj się'], ['register', 'Utwórz konto'], ['demo', 'Demo']] as const;
  return (
    <>
      <div className={forms.segments} aria-label="Sposób dostępu">
        {options.map(([value, label]) => <button key={value} type="button" aria-pressed={mode === value} disabled={busy}
          onClick={() => { setMode(value); setError(null); }}>{label}</button>)}
      </div>
      {(error || notice && mode !== 'demo') && <p className={forms.alert} role="alert">{error ?? notice}</p>}
      {mode === 'demo' ? <DemoProfiles onSelect={onDemo} onBusy={setBusy} /> : (
        <form key={mode} className={forms.stack} onSubmit={submit}>
          <h2>{mode === 'login' ? 'Zaloguj się' : 'Utwórz konto'}</h2>
          <label>E-mail<input name="email" type="email" autoComplete="username" maxLength={254} required /></label>
          <label>Hasło<input name="password" type="password" maxLength={256}
            autoComplete={mode === 'login' ? 'current-password' : 'new-password'}
            minLength={mode === 'register' ? 8 : undefined} required /></label>
          {mode === 'register' && <p className={forms.hint}>Hasło musi mieć co najmniej 8 znaków.</p>}
          <button type="submit" className={forms.primary} disabled={busy}>
            {busy ? 'Chwileczkę…' : mode === 'login' ? 'Wejdź do aplikacji' : 'Zarejestruj się'}
          </button>
        </form>
      )}
    </>
  );
}

function DemoProfiles({ onSelect, onBusy }: { onSelect: (selection: Selection) => void; onBusy: (busy: boolean) => void }) {
  const [profiles, setProfiles] = useState<Profile[] | null>(null);
  const [opening, setOpening] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    const request = new AbortController();
    getProfiles(request.signal).then(setProfiles).catch((failure: unknown) => {
      if (!request.signal.aborted) setError(errorText(failure));
    });
    return () => request.abort();
  }, [attempt]);

  async function choose(profile: Profile) {
    setError(null);
    setOpening(profile.id);
    onBusy(true);
    try { onSelect({ profile, id: (await startSession(profile.id)).sessionId }); }
    catch (failure) { setError(errorText(failure)); }
    finally { setOpening(null); onBusy(false); }
  }

  return (
    <>
      <h2>Wybierz profil demonstracyjny</h2>
      {profiles && <ul className={styles.profiles}>{profiles.map(profile => (
        <li key={profile.id}>
          <button type="button" className={styles.profileChoice} disabled={opening !== null} onClick={() => void choose(profile)}>
            <span className={styles.avatar} data-profile={profile.id} aria-hidden="true">{profile.name[0]}</span>
            <span className={styles.profileCopy}><strong>{profile.name}</strong>
              <small>{profile.city} · {profile.favoriteGenres.join(', ')}</small></span>
            <span aria-hidden="true" className={styles.profileArrow}>
              {opening === profile.id ? '…' : <i className={styles.externalArrow} />}
            </span>
          </button>
        </li>
      ))}</ul>}
      {!profiles && !error && <p role="status" className={styles.muted}>Wczytuję profile…</p>}
      {error && <div className={forms.alert} role="alert"><p>{error}</p>
        {!profiles && <button className={forms.secondary} type="button" onClick={() => { setError(null); setAttempt(value => value + 1); }}>
          Spróbuj ponownie
        </button>}
      </div>}
    </>
  );
}
