import { useEffect, useRef, useState, type FormEvent, type KeyboardEvent, type ReactNode } from 'react';
import Markdown from 'react-markdown';
import { ApiError, getCities, sendMessage, type Profile, type Recommendation } from './api';
import { Brand } from './Brand';
import { Recommendations } from './Recommendations';
import styles from './Cinema.module.css';

type Message = { id: number; role: 'user' | 'assistant'; text: string; cards?: Recommendation[] };
type Question = { text: string; city: string | null };

const suggestions = [
  ['Dziś po 19:00', 'Co grają dziś po 19:00?'],
  ['Film familijny', 'Jaki film familijny polecasz na weekend?'],
  ['Seanse z napisami', 'Znajdź najbliższe seanse z napisami.'],
];

const cityLabels: Record<string, string> = {
  lodz: 'Łódź', krakow: 'Kraków', gdansk: 'Gdańsk', bilgoraj: 'Biłgoraj',
  wroclaw: 'Wrocław', poznan: 'Poznań', trojmiasto: 'Trójmiasto',
};

function cityLabel(slug: string): string {
  return cityLabels[slug] ?? slug.split('-').map(part => part.charAt(0).toUpperCase() + part.slice(1)).join(' ');
}

export function Chat({ sessionId, profile, isAccount, themeToggle, onAccountExpired, onExit }: {
  sessionId: string; profile: Profile; isAccount: boolean; themeToggle: ReactNode;
  onAccountExpired: () => void; onExit: () => void;
}) {
  const [city, setCity] = useState('');
  const [cities, setCities] = useState<string[]>([]);
  const [draft, setDraft] = useState('');
  const [messages, setMessages] = useState<Message[]>([]);
  const [pending, setPending] = useState(false);
  const [error, setError] = useState<{ question: Question; detail: string; expired: boolean } | null>(null);
  const operation = useRef<AbortController | null>(null);
  const sequence = useRef(0);
  const log = useRef<HTMLDivElement>(null);
  const results = useRef<HTMLDivElement>(null);
  const input = useRef<HTMLTextAreaElement>(null);

  const latest = messages.findLast(message => message.role === 'assistant');
  const homeSlug = profile.city.toLowerCase().replace(/ł/g, 'l').normalize('NFD').replace(/\p{M}/gu, '').replace(/\s+/g, '-');

  useEffect(() => {
    const request = new AbortController();
    getCities(request.signal).then(setCities).catch(() => {
      // Profil zachowuje swoje miasto. Użytkownik może też wpisać miasto w pytaniu.
    });
    return () => {
      request.abort();
      operation.current?.abort();
    };
  }, []);

  useEffect(() => {
    const element = log.current;
    if (element && element.scrollHeight > element.clientHeight) element.scrollTop = element.scrollHeight;
  }, [messages, pending, error]);

  useEffect(() => { if (results.current) results.current.scrollTop = 0; }, [latest]);

  async function ask(question: Question, retry = false) {
    const text = question.text.trim();
    if (!text || operation.current || error?.expired) return;

    const request = new AbortController();
    operation.current = request;
    setPending(true);
    setError(null);
    if (!retry) {
      const id = ++sequence.current;
      setMessages(previous => [...previous, { id, role: 'user', text }]);
      setDraft('');
    }

    try {
      const reply = await sendMessage(sessionId, text, question.city, request.signal);
      if (!request.signal.aborted) {
        const id = ++sequence.current;
        setMessages(previous => [...previous, { id, role: 'assistant', text: reply.answer, cards: reply.cards }]);
      }
    } catch (failure) {
      if (!request.signal.aborted) {
        if (isAccount && failure instanceof ApiError && failure.status === 401) {
          onAccountExpired();
          return;
        }
        setError({
          question,
          detail: failure instanceof Error ? failure.message : 'Coś poszło nie tak. Spróbuj ponownie.',
          expired: failure instanceof ApiError && failure.status === 410,
        });
      }
    } finally {
      if (!request.signal.aborted) {
        operation.current = null;
        setPending(false);
      }
    }
  }

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    void ask({ text: draft, city: city || null });
  }

  function onComposerKey(event: KeyboardEvent<HTMLTextAreaElement>) {
    if (event.key === 'Enter' && !event.shiftKey && !event.nativeEvent.isComposing) {
      event.preventDefault();
      event.currentTarget.form?.requestSubmit();
    }
  }

  return (
    <div className={styles.chatPage}>
      <header className={styles.chatHeader}>
        <Brand />
        <div className={styles.actions}>
          <label className={styles.city}>
            <span>Miasto</span>
            <select value={city} onChange={event => setCity(event.target.value)} disabled={pending}>
              <option value="">{profile.city || 'Dowolne miasto'}</option>
              {cities.filter(slug => slug !== homeSlug).map(slug => (
                <option key={slug} value={slug}>{cityLabel(slug)}</option>
              ))}
            </select>
          </label>
          <button type="button" className={styles.switchProfile} onClick={onExit} aria-label={isAccount ? 'Wróć do panelu konta' : 'Zmień profil'}>
            <span className={styles.miniAvatar} data-profile={profile.id} aria-hidden="true">{profile.name[0]}</span>
            <span className={styles.activeName}>{profile.name}</span>
            <span className={styles.switchLabel}>{isAccount ? 'Panel' : <>Zmień<span className={styles.switchSuffix}> profil</span></>}</span>
          </button>
          {themeToggle}
        </div>
      </header>
      <main className={styles.chatLayout}>
        <section className={styles.conversation} aria-labelledby="chat-title">
          <div className={styles.conversationTitle}>
            <h1 id="chat-title">Rozmowa</h1>
            <span className={styles.contextName}>{profile.name}</span>
          </div>
          <div className={styles.transcript} ref={log} role="log" aria-label="Wiadomości">
            {messages.length === 0 && (
              <div className={styles.welcome}>
                <h2>Co dziś <em>gramy?</em></h2>
                <p>Podaj gatunek, tytuł albo porę. Znajdę coś w repertuarze.</p>
                <div className={styles.suggestions}>
                  {suggestions.map(([label, text]) => <button type="button" key={label}
                    onClick={() => { setDraft(text); input.current?.focus(); }}>{label}</button>)}
                </div>
              </div>
            )}
            {messages.map(message => (
              <article key={message.id} className={message.role === 'user' ? styles.userMessage : styles.agentMessage}>
                <span className={styles.speaker}>{message.role === 'user' ? 'Ty' : 'CinemaAgent'}</span>
                {message.role === 'assistant' ? (
                  <div className={styles.markdown}>
                    <Markdown skipHtml components={{ a: ({ children }) => <span>{children}</span>, img: () => null }}>
                      {message.text}
                    </Markdown>
                  </div>
                ) : <p>{message.text}</p>}
                {!!message.cards?.length && <div className={styles.mobileCards}><Recommendations cards={message.cards} /></div>}
              </article>
            ))}
            {pending && <p className={styles.pending} role="status"><span aria-hidden="true" />Szukam seansów…</p>}
            {error && (
              <div className={styles.error} role="alert">
                <p>{error.detail}</p>
                <button type="button" onClick={error.expired ? onExit : () => void ask(error.question, true)}>
                  {error.expired ? 'Wybierz profil' : 'Ponów pytanie'}
                </button>
              </div>
            )}
          </div>
          <form className={styles.composer} onSubmit={submit}>
            <label htmlFor="message" className="visuallyHidden">Wiadomość do agenta</label>
            <textarea id="message" ref={input} rows={2} placeholder="Zapytaj o film lub seans…" value={draft}
              maxLength={1500} onChange={event => setDraft(event.target.value)} onKeyDown={onComposerKey} />
            <button type="submit" disabled={!draft.trim() || pending || error?.expired}>
              Wyślij <span aria-hidden="true">↑</span>
            </button>
          </form>
        </section>
        <aside className={styles.results} aria-labelledby="results-title">
          <div className={styles.resultsTitle}><h2 id="results-title">Polecane seanse</h2></div>
          {latest?.cards?.length ? <div className={styles.resultsScroll} ref={results} role="region" tabIndex={0}
            aria-label="Lista polecanych seansów"><Recommendations cards={latest.cards} /></div> : (
            <div className={styles.resultsEmpty}>
              <span className={styles.ticketOutline} aria-hidden="true" />
              <p>{latest ? 'Brak kafelków w ostatniej odpowiedzi.' : 'Tutaj pojawią się seanse wybrane przez agenta.'}</p>
            </div>
          )}
        </aside>
      </main>
    </div>
  );
}
