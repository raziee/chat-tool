export interface AuthResponse {
  token: string;
  email: string;
}

export interface UserResponse {
  id: string;
  email: string;
}

export interface Session {
  id: string;
  title: string;
  provider: string;
  model: string;
  createdAt: string;
  updatedAt: string;
}

export interface SessionDetail extends Session {
  systemPrompt?: string;
}

export interface Message {
  id: string;
  role: 'user' | 'assistant' | 'system';
  content: string;
  createdAt: string;
}

export interface AiConfig {
  provider: string;
  providerName: string;
  model?: string | null;
  isLocal: boolean;
  defaultBaseUrl?: string | null;
}
