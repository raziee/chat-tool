import { useCallback, useState } from 'react';
import { api, streamMessage } from '../services/api';
import type { Message } from '../types';

export function useChatStream(sessionId: string | null) {
  const [messages, setMessages] = useState<Message[]>([]);
  const [streaming, setStreaming] = useState(false);
  const [streamingContent, setStreamingContent] = useState('');
  const [error, setError] = useState<string | null>(null);

  const setMessagesList = useCallback((msgs: Message[]) => {
    setMessages(msgs);
  }, []);

  const sendMessage = useCallback(
    async (content: string) => {
      if (!sessionId || !content.trim()) return;

      setStreaming(true);
      setStreamingContent('');
      setError(null);

      let accumulated = '';
      await streamMessage(
        sessionId,
        content,
        (token) => {
          accumulated += token;
          setStreamingContent(accumulated);
        },
        async () => {
          const msgs = await api.messages.list(sessionId);
          setMessagesList(msgs);
          setStreamingContent('');
          setStreaming(false);
        },
        (err) => {
          setError(err);
          setStreaming(false);
          setStreamingContent('');
        },
        async () => {
          const msgs = await api.messages.list(sessionId);
          setMessagesList(msgs.filter((m) => m.content.trim() !== '' || m.role === 'user'));
        },
      );
    },
    [sessionId, setMessagesList],
  );

  return { messages, streaming, streamingContent, error, sendMessage, setMessagesList };
}
