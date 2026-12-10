export interface Profile {
  id: string;
  name: string;
  city: string;
  favoriteGenres: string[];
}

export interface ProfileData {
  name: string;
  birthDate: string;
  city: string;
  liked: string[];
  excluded: string[];
  subtitlesOnly: boolean;
  network: string | null;
  preferredTime: string;
  description: string;
}

export interface Account {
  email: string;
  profile: ProfileData | null;
}

export interface Group {
  id: string;
  name: string;
  inviteCode: string;
}

export interface GroupProfile {
  genreScores: Record<string, number>;
  excluded: string[];
  subtitlesOnly: boolean;
  minAge: number;
  city: string | null;
  memberCount: number;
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

async function request<T>(path: string, { signal, body, method = body ? 'POST' : 'GET' }:
  { signal?: AbortSignal; body?: object; method?: string } = {}): Promise<T> {
  let response: Response;
  try {
    response = await fetch(`/api/${path}`, {
      signal,
      method,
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

  return response.status === 204 ? undefined as T : response.json();
}

export const getProfiles = (signal: AbortSignal) => request<Profile[]>('profiles', { signal });
export const getCities = (signal: AbortSignal) => request<string[]>('cities', { signal });
export const startSession = (profileId: string) => request<{ sessionId: string }>('sessions', { body: { profileId } });
export const sendMessage = (sessionId: string, message: string, city: string | null, signal: AbortSignal) =>
  request<ChatReply>('chat', { signal, body: { sessionId, message, city } });

export const getAccount = (signal: AbortSignal) => request<Account>('account', { signal });
export const authenticate = (mode: 'login' | 'register', email: string, password: string) =>
  request<Account>(`account/${mode}`, { body: { email, password } });
export const signOut = () => request<void>('account', { method: 'DELETE' });
export const saveProfile = (body: ProfileData) => request<ProfileData>('account/profile', { method: 'PUT', body });
export const getGroups = (signal?: AbortSignal) => request<Group[]>('account/groups', { signal });
export const createGroup = (name: string) => request<Group>('account/groups', { body: { name } });
export const joinGroup = (inviteCode: string) => request<void>('account/groups/join', { body: { inviteCode } });
export const getGroupProfile = (id: string, signal: AbortSignal) =>
  request<{ profile: GroupProfile | null }>(`account/groups/${id}/profile`, { signal });
export const startAccountChat = (groupId: string | null) =>
  request<{ sessionId: string; profile: Profile }>('account/chat', { body: { groupId } });

export function errorText(error: unknown) {
  return error instanceof Error ? error.message : 'Coś poszło nie tak. Spróbuj ponownie.';
}
