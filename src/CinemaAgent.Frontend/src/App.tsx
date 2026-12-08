import { useEffect, useState } from 'react';
import { getProfiles, startSession, type Profile } from './api';
import { Brand } from './Brand';
import { Chat } from './Chat';
import styles from './Cinema.module.css';

export function App() {
  const [profiles, setProfiles] = useState<Profile[] | null>(null);
  const [selection, setSelection] = useState<{ profile: Profile; id: string } | null>(null);
  const [opening, setOpening] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    const request = new AbortController();
    getProfiles(request.signal).then(setProfiles).catch((failure: unknown) => {
      if (!request.signal.aborted) setError(failure instanceof Error ? failure.message : 'Nie udało się wczytać profili.');
    });
    return () => request.abort();
  }, [attempt]);

  async function choose(profile: Profile) {
    if (opening) return;
    setError(null);
    setOpening(profile.id);
    try {
      const { sessionId } = await startSession(profile.id);
      setSelection({ profile, id: sessionId });
    } catch (failure) {
      setError(failure instanceof Error ? failure.message : 'Nie udało się otworzyć rozmowy.');
    } finally {
      setOpening(null);
    }
  }

  if (selection) {
    return (
      <Chat key={selection.id} sessionId={selection.id} profile={selection.profile}
        onExit={() => setSelection(null)} />
    );
  }

  return (
    <div className={styles.loginPage}>
      <header className={styles.loginHeader}><Brand /></header>
      <main className={styles.loginMain}>
        <section className={styles.loginIntro} aria-labelledby="welcome-title">
          <div className={styles.spotlight} aria-hidden="true" />
          <h1 id="welcome-title">Na co dziś<br />do <em>kina?</em></h1>
          <p>Opowiedz, na co masz ochotę. Dobiorę film i znajdę seans w Twoim mieście.</p>
        </section>
        <section className={styles.profilePanel} aria-labelledby="profile-title">
          <h2 id="profile-title">Wybierz profil demonstracyjny</h2>
          {profiles && (
            <ul className={styles.profiles}>
              {profiles.map(profile => (
                <li key={profile.id}>
                  <button type="button" className={styles.profileChoice} disabled={opening !== null}
                    onClick={() => void choose(profile)}>
                    <span className={styles.avatar} data-profile={profile.id} aria-hidden="true">{profile.name[0]}</span>
                    <span className={styles.profileCopy}>
                      <strong>{profile.name}</strong>
                      <small>{profile.city} <span aria-hidden="true">·</span> {profile.favoriteGenres.join(', ')}</small>
                    </span>
                    <span aria-hidden="true" className={styles.profileArrow}>
                      {opening === profile.id ? '…' : <i className={styles.externalArrow} />}
                    </span>
                  </button>
                </li>
              ))}
            </ul>
          )}
          {!profiles && !error && <p role="status" className={styles.muted}>Wczytuję profile…</p>}
          {error && (
            <div className={styles.error} role="alert">
              <p>{error}</p>
              {!profiles && <button type="button" onClick={() => { setError(null); setAttempt(attempt + 1); }}>
                Spróbuj ponownie
              </button>}
            </div>
          )}
        </section>
      </main>
    </div>
  );
}
