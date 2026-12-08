export interface Profile {
  id: string;
  name: string;
  city: string;
  favoriteGenres: string[];
}

export interface Screening {
  reference: string;
  cinema: string;
  city: string;
  date: string;
  time: string;
  format: string | null;
  room: string | null;
  ticketUrl: string | null;
}

export interface Recommendation {
  movieId: string;
  title: string;
  ageRating: string | null;
  genres: string[];
  minutes: number | null;
  reason: string | null;
  screenings: Screening[];
}

export interface ChatReply {
  answer: string;
  cards: Recommendation[];
}

export class ApiError extends Error {
  constructor(message: string, public readonly status: number) {
    super(message);
  }
}

async function request<T>(path: string, signal?: AbortSignal, body?: object): Promise<T> {
  let response: Response;
  try {
    response = await fetch(`/api/${path}`, {
      signal,
      method: body ? 'POST' : 'GET',
      headers: body ? { 'Content-Type': 'application/json' } : undefined,
      body: body ? JSON.stringify(body) : undefined,
    });
  } catch (error) {
    if (signal?.aborted) throw error;
    throw new ApiError('Nie można połączyć się z CinemaAgent. Sprawdź, czy serwer działa.', 0);
  }

  if (!response.ok) {
    const problem = await response.json().catch(() => null);
    throw new ApiError(problem?.detail || 'Serwer CinemaAgent jest chwilowo niedostępny.', response.status);
  }

  return response.json();
}

export const getProfiles = (signal: AbortSignal) => request<Profile[]>('profiles', signal);
export const getCities = (signal: AbortSignal) => request<string[]>('cities', signal);
export const startSession = (profileId: string) => request<{ sessionId: string }>('sessions', undefined, { profileId });
export const sendMessage = (sessionId: string, message: string, city: string | null, signal: AbortSignal) =>
  request<ChatReply>('chat', signal, { sessionId, message, city });
