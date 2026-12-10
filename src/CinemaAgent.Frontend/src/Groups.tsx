import { useEffect, useState, type FormEvent } from 'react';
import { ApiError, createGroup, errorText, getGroupProfile, getGroups, joinGroup, type Group, type GroupProfile } from './api';
import forms from './Account.module.css';

export function Groups({ onExpired, onStartChat, chatBusy }: {
  onExpired: () => void; onStartChat: (id: string) => Promise<void>; chatBusy: boolean;
}) {
  const [groups, setGroups] = useState<Group[] | null>(null);
  const [selected, setSelected] = useState<string | null>(null);
  const [attempt, setAttempt] = useState(0);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [status, setStatus] = useState<string | null>(null);

  useEffect(() => {
    const request = new AbortController();
    getGroups(request.signal).then(setGroups).catch((failure: unknown) => {
      if (request.signal.aborted) return;
      if (failure instanceof ApiError && failure.status === 401) onExpired();
      else setError(errorText(failure));
    });
    return () => request.abort();
  }, [attempt, onExpired]);

  async function submit(event: FormEvent<HTMLFormElement>, mode: 'create' | 'join') {
    event.preventDefault();
    const form = event.currentTarget;
    const value = String(new FormData(form).get('value') ?? '').trim();
    if (!value || busy) return;
    setBusy(true);
    setError(null);
    setStatus(null);
    try {
      if (mode === 'create') {
        const group = await createGroup(value);
        setGroups(previous => [...(previous ?? []), group].sort((a, b) => a.name.localeCompare(b.name, 'pl')));
        setSelected(group.id);
        setStatus(`Utworzono grupę ${group.name}.`);
        form.reset();
      } else {
        await joinGroup(value);
        setStatus('Dołączono do grupy.');
        form.reset();
        setGroups(await getGroups());
      }
    } catch (failure) {
      if (failure instanceof ApiError && failure.status === 401) onExpired();
      else setError(errorText(failure));
    } finally { setBusy(false); }
  }

  async function copy(code: string) {
    try {
      await navigator.clipboard.writeText(code);
      setStatus('Skopiowano kod zaproszenia.');
    } catch {
      setStatus('Zaznacz i skopiuj kod zaproszenia widoczny na liście.');
    }
  }

  return (
    <div className={forms.groupLayout}>
      <section className={forms.panel} aria-labelledby="group-list">
        <h2 id="group-list">Moje grupy</h2>
        {error && <p role="alert" className={forms.alert}>{error}</p>}
        {status && <p role="status" className={forms.status}>{status}</p>}
        {!groups && !error && <p role="status" className={forms.hint}>Wczytuję grupy…</p>}
        {(!groups && error || error && status) && <button className={forms.secondary} type="button"
          onClick={() => { setError(null); setAttempt(value => value + 1); }}>Odśwież listę</button>}
        {groups?.length === 0 && <p className={forms.hint}>Tutaj pojawią się grupy, do których należysz.</p>}
        <ul className={forms.groupList}>
          {groups?.map(group => (
            <li key={group.id}>
              <h3>{group.name}</h3>
              <div className={forms.codeRow}><span className={forms.hint}>Kod zaproszenia</span><code>{group.inviteCode}</code>
                <button className={forms.secondary} type="button" onClick={() => void copy(group.inviteCode)}>Kopiuj</button></div>
              <div className={forms.buttonRow}>
                <button className={forms.primary} type="button" disabled={busy || chatBusy}
                  onClick={() => void onStartChat(group.id)}>Rozmowa grupowa</button>
                <button className={forms.secondary} type="button" aria-expanded={selected === group.id}
                  onClick={() => setSelected(selected === group.id ? null : group.id)}>Profil grupy</button>
              </div>
              {selected === group.id && <GroupDetails key={group.id} id={group.id} onExpired={onExpired} />}
            </li>
          ))}
        </ul>
      </section>
      <div className={forms.stack}>
        {(['create', 'join'] as const).map(mode => (
          <form key={mode} className={`${forms.panel} ${forms.stack}`} onSubmit={event => void submit(event, mode)}>
            <h2>{mode === 'create' ? 'Utwórz grupę' : 'Dołącz do grupy'}</h2>
            <label>{mode === 'create' ? 'Nazwa grupy' : 'Kod zaproszenia'}
              <input name="value" type="text" maxLength={mode === 'create' ? 100 : 128} required /></label>
            <button type="submit" className={forms.secondary} disabled={busy || chatBusy || groups === null}>
              {mode === 'create' ? 'Utwórz grupę' : 'Dołącz do grupy'}
            </button>
          </form>
        ))}
      </div>
    </div>
  );
}

function GroupDetails({ id, onExpired }: { id: string; onExpired: () => void }) {
  const [profile, setProfile] = useState<GroupProfile | null | undefined>(undefined);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    const request = new AbortController();
    getGroupProfile(id, request.signal).then(result => setProfile(result.profile)).catch((failure: unknown) => {
      if (request.signal.aborted) return;
      if (failure instanceof ApiError && failure.status === 401) onExpired();
      else setError(errorText(failure));
    });
    return () => request.abort();
  }, [id, onExpired]);

  if (error) return <p className={forms.alert} role="alert">{error}</p>;
  if (profile === undefined) return <p className={forms.hint} role="status">Wczytuję profil grupy…</p>;
  if (profile === null) return <p className={forms.hint}>Grupa czeka na pierwszy uzupełniony profil.</p>;
  const genres = Object.entries(profile.genreScores).sort((a, b) => b[1] - a[1]).map(([genre]) => genre);
  return (
    <dl className={forms.details}>
      <div><dt>Uzupełnione profile</dt><dd>{profile.memberCount}</dd></div>
      <div><dt>Wiek najmłodszej osoby</dt><dd>{profile.minAge}</dd></div>
      <div><dt>Miasto</dt><dd>{profile.city || 'Dowolne'}</dd></div>
      <div><dt>Wersja językowa</dt><dd>{profile.subtitlesOnly ? 'Tylko napisy' : 'Dowolna'}</dd></div>
      <div><dt>Lubiane gatunki</dt><dd>{genres.join(', ') || 'Brak'}</dd></div>
      <div><dt>Wykluczone gatunki</dt><dd>{profile.excluded.join(', ') || 'Brak'}</dd></div>
    </dl>
  );
}
