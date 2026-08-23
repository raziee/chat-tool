import { useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { api, streamMessage } from '../services/api';
import { useChatStore } from '../store';
import { useChatStream } from '../hooks/useChatStream';
import { ChatInput } from './ChatInput';
import { MessageBubble } from './MessageBubble';
import type { AiConfig } from '../types';

export function ChatWindow() {
  const { t } = useTranslation();
  const { activeSession, activeSessionId, createSession } = useChatStore();
  const { messages, streaming, streamingContent, error, sendMessage, setMessagesList } =
    useChatStream(activeSessionId);
  const bottomRef = useRef<HTMLDivElement>(null);
  const [showSystemPrompt, setShowSystemPrompt] = useState(false);
  const [systemPrompt, setSystemPrompt] = useState('');
  const [aiConfig, setAiConfig] = useState<AiConfig | null>(null);
  const [model, setModel] = useState('');
  const [models, setModels] = useState<string[]>([]);
  const [loadingModels, setLoadingModels] = useState(false);
  const [creating, setCreating] = useState(false);

  useEffect(() => {
    api.ai.config().then((cfg) => {
      setAiConfig(cfg);
      if (cfg.model) setModel(cfg.model);
    }).catch(() => setAiConfig(null));

    setLoadingModels(true);
    api.ai.models()
      .then((list) => {
        setModels(list);
        setModel((current) =>
          current && list.includes(current) ? current : list[0] ?? current,
        );
      })
      .catch(() => setModels([]))
      .finally(() => setLoadingModels(false));
  }, []);

  useEffect(() => {
    if (activeSessionId) {
      api.messages.list(activeSessionId).then(setMessagesList);
      if (activeSession) {
        setSystemPrompt(activeSession.systemPrompt ?? '');
        setModel(activeSession.model);
      }
    } else {
      setMessagesList([]);
    }
  }, [activeSessionId, activeSession, setMessagesList]);

  useEffect(() => {
    bottomRef.current?.scrollIntoView({ behavior: 'smooth' });
  }, [messages, streamingContent]);

  const handleNewChat = async () => {
    setCreating(true);
    try {
      await createSession(model || undefined);
    } finally {
      setCreating(false);
    }
  };

  const handleSend = async (content: string) => {
    if (!activeSessionId) {
      setCreating(true);
      try {
        const session = await createSession(model || undefined);
        if (systemPrompt) {
          await api.sessions.update(session.id, { systemPrompt });
        }
        await streamAfterCreate(session.id, content);
      } finally {
        setCreating(false);
      }
      return;
    }

    if (systemPrompt !== activeSession?.systemPrompt) {
      await api.sessions.update(activeSessionId, { systemPrompt });
    }
    await sendMessage(content);
  };

  const streamAfterCreate = async (sessionId: string, content: string) => {
    await streamMessage(
      sessionId,
      content,
      () => {},
      async () => {
        const msgs = await api.messages.list(sessionId);
        setMessagesList(msgs);
      },
      (err) => alert(err),
      async () => {
        const msgs = await api.messages.list(sessionId);
        setMessagesList(msgs.filter((m) => m.content.trim() !== '' || m.role === 'user'));
      },
    );
  };

  const handleAttach = async (file: File) => {
    if (!activeSessionId) return;
    try {
      await api.messages.upload(activeSessionId, file);
      const msgs = await api.messages.list(activeSessionId);
      setMessagesList(msgs);
    } catch (e) {
      alert(e instanceof Error ? e.message : t('errors.network'));
    }
  };

  if (!activeSessionId) {
    return (
      <div className="flex-1 flex flex-col items-center justify-center bg-gray-50 p-8">
        <h2 className="text-2xl font-bold text-gray-800 mb-2">{t('chat.emptyState')}</h2>
        {aiConfig && (
          <p className="text-sm text-gray-500 mb-4">
            {aiConfig.providerName}
            {model ? ` · ${model}` : ''}
          </p>
        )}
        <div className="flex gap-3 mb-6 mt-2">
          <select
            value={model}
            onChange={(e) => setModel(e.target.value)}
            disabled={loadingModels || (models.length === 0 && !model)}
            className="border border-gray-200 rounded-lg px-3 py-2 text-sm min-w-48 disabled:opacity-50"
          >
            {loadingModels ? (
              <option value="">{t('chat.loadingModels')}</option>
            ) : models.length > 0 ? (
              models.map((m) => <option key={m} value={m}>{m}</option>)
            ) : model ? (
              <option value={model}>{model}</option>
            ) : (
              <option value="">{t('chat.noModels')}</option>
            )}
          </select>
        </div>
        <button
          type="button"
          onClick={handleNewChat}
          disabled={creating || loadingModels || (!model && models.length === 0)}
          className="bg-blue-600 text-white px-6 py-3 rounded-xl font-medium hover:bg-blue-700 disabled:opacity-50"
        >
          {t('common.newChat')}
        </button>
      </div>
    );
  }

  return (
    <div className="flex-1 flex flex-col bg-gray-50">
      <div className="flex-1 overflow-y-auto px-6 py-4">
        {messages.map((msg) => (
          <MessageBubble key={msg.id} message={msg} />
        ))}
        {streaming && streamingContent && (
          <MessageBubble
            message={{
              id: 'streaming',
              role: 'assistant',
              content: streamingContent,
              createdAt: new Date().toISOString(),
            }}
          />
        )}
        {streaming && !streamingContent && (
          <p className="text-gray-400 text-sm text-center py-4">{t('chat.thinking')}</p>
        )}
        {error && (
          <div className="bg-red-50 text-red-600 text-sm rounded-lg px-4 py-3 mb-4">{error}</div>
        )}
        <div ref={bottomRef} />
      </div>
      <ChatInput
        onSend={handleSend}
        onAttach={handleAttach}
        disabled={streaming || creating}
        systemPrompt={systemPrompt}
        onSystemPromptChange={setSystemPrompt}
        showSystemPrompt={showSystemPrompt}
        onToggleSystemPrompt={() => setShowSystemPrompt((v) => !v)}
      />
    </div>
  );
}
