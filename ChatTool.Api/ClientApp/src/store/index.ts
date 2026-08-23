import { create } from 'zustand';
import { api } from '../services/api';
import type { Session, SessionDetail } from '../types';

interface AuthState {
  token: string | null;
  email: string | null;
  setAuth: (token: string, email: string) => void;
  logout: () => void;
  isAuthenticated: () => boolean;
}

export const useAuthStore = create<AuthState>((set, get) => ({
  token: localStorage.getItem('token'),
  email: localStorage.getItem('email'),
  setAuth: (token, email) => {
    localStorage.setItem('token', token);
    localStorage.setItem('email', email);
    set({ token, email });
  },
  logout: () => {
    localStorage.removeItem('token');
    localStorage.removeItem('email');
    set({ token: null, email: null });
  },
  isAuthenticated: () => !!get().token,
}));

interface ChatState {
  sessions: Session[];
  activeSessionId: string | null;
  activeSession: SessionDetail | null;
  setSessions: (sessions: Session[]) => void;
  setActiveSession: (session: SessionDetail | null) => void;
  setActiveSessionId: (id: string | null) => void;
  loadSessions: () => Promise<void>;
  createSession: (model?: string) => Promise<SessionDetail>;
  deleteSession: (id: string) => Promise<void>;
}

export const useChatStore = create<ChatState>((set, get) => ({
  sessions: [],
  activeSessionId: null,
  activeSession: null,
  setSessions: (sessions) => set({ sessions }),
  setActiveSession: (session) => set({ activeSession: session, activeSessionId: session?.id ?? null }),
  setActiveSessionId: (id) => set({ activeSessionId: id }),
  loadSessions: async () => {
    const sessions = await api.sessions.list();
    set({ sessions });
  },
  createSession: async (model) => {
    const session = await api.sessions.create({ model });
    await get().loadSessions();
    set({ activeSession: session, activeSessionId: session.id });
    return session;
  },
  deleteSession: async (id) => {
    await api.sessions.delete(id);
    const { activeSessionId } = get();
    await get().loadSessions();
    if (activeSessionId === id) {
      set({ activeSession: null, activeSessionId: null });
    }
  },
}));
