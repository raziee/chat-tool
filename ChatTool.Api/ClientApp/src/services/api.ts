import type {
  AiConfig,
  AuthResponse,
  Message,
  Session,
  SessionDetail,
  UserResponse,
} from '../types';

const API_BASE = '/api';

function getToken(): string | null {
  return localStorage.getItem('token');
}

function parseSseEvents(buffer: string): { events: SseEvent[]; rest: string } {
  const events: SseEvent[] = [];
  const blocks = buffer.split('\n\n');
  const rest = blocks.pop() ?? '';

  for (const block of blocks) {
    const lines = block.split('\n').map((l) => l.trimEnd());
    let eventType = 'message';
    let data = '';

    for (const line of lines) {
      if (line.startsWith('event:')) eventType = line.slice(6).trim();
      if (line.startsWith('data:')) data = line.slice(5).trim();
    }

    if (data) events.push({ eventType, data });
  }

  return { events, rest };
}

interface SseEvent {
  eventType: string;
  data: string;
}

async function request<T>(
  path: string,
  options: RequestInit = {},
): Promise<T> {
  const token = getToken();
  const headers: Record<string, string> = {
    ...(options.headers as Record<string, string>),
  };

  if (token) headers['Authorization'] = `Bearer ${token}`;
  if (!(options.body instanceof FormData)) {
    headers['Content-Type'] = headers['Content-Type'] ?? 'application/json';
  }

  const response = await fetch(`${API_BASE}${path}`, { ...options, headers });

  if (response.status === 401) {
    localStorage.removeItem('token');
    window.location.href = '/login';
    throw new Error('Unauthorized');
  }

  if (!response.ok) {
    const error = await response.json().catch(() => ({ detail: 'خطا در ارتباط با سرور' }));
    throw new Error(error.detail ?? 'خطا در ارتباط با سرور');
  }

  if (response.status === 204) return undefined as T;
  return response.json();
}

export const api = {
  auth: {
    register: (email: string, password: string) =>
      request<AuthResponse>('/auth/register', {
        method: 'POST',
        body: JSON.stringify({ email, password }),
      }),
    login: (email: string, password: string) =>
      request<AuthResponse>('/auth/login', {
        method: 'POST',
        body: JSON.stringify({ email, password }),
      }),
    me: () => request<UserResponse>('/auth/me'),
  },

  ai: {
    config: () => request<AiConfig>('/ai/config'),
    models: () => request<string[]>('/ai/models'),
  },

  sessions: {
    list: () => request<Session[]>('/sessions'),
    get: (id: string) => request<SessionDetail>(`/sessions/${id}`),
    create: (data?: { model?: string; title?: string; systemPrompt?: string }) =>
      request<SessionDetail>('/sessions', {
        method: 'POST',
        body: JSON.stringify(data ?? {}),
      }),
    update: (id: string, data: { title?: string; systemPrompt?: string }) =>
      request<SessionDetail>(`/sessions/${id}`, {
        method: 'PATCH',
        body: JSON.stringify(data),
      }),
    delete: (id: string) =>
      request<void>(`/sessions/${id}`, { method: 'DELETE' }),
  },

  messages: {
    list: (sessionId: string) =>
      request<Message[]>(`/sessions/${sessionId}/messages`),
    upload: (sessionId: string, file: File) => {
      const formData = new FormData();
      formData.append('file', file);
      return request<{ id: string; fileName: string }>(
        `/sessions/${sessionId}/messages/upload`,
        { method: 'POST', body: formData },
      );
    },
  },
};

export async function streamMessage(
  sessionId: string,
  content: string,
  onToken: (token: string) => void,
  onDone: (messageId: string) => void,
  onError: (error: string) => void,
  onStreamStart?: () => void,
): Promise<void> {
  const token = getToken();
  const response = await fetch(`${API_BASE}/sessions/${sessionId}/messages`, {
    method: 'POST',
    headers: {
      'Content-Type': 'application/json',
      Authorization: `Bearer ${token}`,
    },
    body: JSON.stringify({ content }),
  });

  if (!response.ok) {
    const error = await response.json().catch(() => ({ detail: 'خطا' }));
    onError(error.detail ?? 'خطا');
    return;
  }

  onStreamStart?.();

  const reader = response.body?.getReader();
  if (!reader) {
    onError('بدنه پاسخ خالی است');
    return;
  }

  const decoder = new TextDecoder();
  let buffer = '';

  while (true) {
    const { done, value } = await reader.read();
    if (done) break;

    buffer += decoder.decode(value, { stream: true });
    const { events, rest } = parseSseEvents(buffer);
    buffer = rest;

    for (const { eventType, data } of events) {
      try {
        const parsed = JSON.parse(data) as { content?: string; messageId?: string; detail?: string };
        if (eventType === 'error' || parsed.detail) {
          onError(parsed.detail ?? 'خطا در تولید پاسخ');
          return;
        }
        if (parsed.content !== undefined) onToken(parsed.content);
        if (parsed.messageId) onDone(parsed.messageId);
      } catch {
        // ignore malformed chunks
      }
    }
  }
}
