import { useRef } from 'react';
import { useTranslation } from 'react-i18next';

interface Props {
  onSend: (content: string) => void;
  onAttach?: (file: File) => void;
  disabled?: boolean;
  systemPrompt?: string;
  onSystemPromptChange?: (prompt: string) => void;
  showSystemPrompt?: boolean;
  onToggleSystemPrompt?: () => void;
}

export function ChatInput({
  onSend,
  onAttach,
  disabled,
  systemPrompt,
  onSystemPromptChange,
  showSystemPrompt,
  onToggleSystemPrompt,
}: Props) {
  const { t } = useTranslation();
  const textareaRef = useRef<HTMLTextAreaElement>(null);
  const fileRef = useRef<HTMLInputElement>(null);

  const handleSend = () => {
    const value = textareaRef.current?.value.trim();
    if (!value) return;
    onSend(value);
    if (textareaRef.current) textareaRef.current.value = '';
  };

  const handleKeyDown = (e: React.KeyboardEvent) => {
    if (e.key === 'Enter' && !e.shiftKey) {
      e.preventDefault();
      handleSend();
    }
  };

  return (
    <div className="border-t border-gray-200 bg-white p-4">
      {showSystemPrompt && (
        <div className="mb-3">
          <label className="block text-xs text-gray-500 mb-1">{t('chat.systemPrompt')}</label>
          <textarea
            dir="rtl"
            value={systemPrompt ?? ''}
            onChange={(e) => onSystemPromptChange?.(e.target.value)}
            placeholder={t('chat.systemPromptPlaceholder')}
            className="w-full border border-gray-200 rounded-lg px-3 py-2 text-sm resize-none focus:outline-none focus:ring-2 focus:ring-blue-500"
            rows={2}
          />
        </div>
      )}
      <div className="flex items-end gap-2">
        <button
          type="button"
          onClick={onToggleSystemPrompt}
          className="p-2 text-gray-400 hover:text-gray-600 rounded-lg hover:bg-gray-100"
          title={t('chat.systemPrompt')}
        >
          ⚙
        </button>
        {onAttach && (
          <>
            <button
              type="button"
              onClick={() => fileRef.current?.click()}
              className="p-2 text-gray-400 hover:text-gray-600 rounded-lg hover:bg-gray-100"
              title={t('chat.attachFile')}
            >
              📎
            </button>
            <input
              ref={fileRef}
              type="file"
              className="hidden"
              accept=".txt,.pdf,.jpg,.jpeg,.png,.webp"
              onChange={(e) => {
                const file = e.target.files?.[0];
                if (file) onAttach(file);
                e.target.value = '';
              }}
            />
          </>
        )}
        <textarea
          ref={textareaRef}
          dir="rtl"
          placeholder={t('chat.placeholder')}
          disabled={disabled}
          onKeyDown={handleKeyDown}
          rows={1}
          className="flex-1 border border-gray-200 rounded-xl px-4 py-3 text-sm resize-none focus:outline-none focus:ring-2 focus:ring-blue-500 disabled:opacity-50 max-h-32"
        />
        <button
          type="button"
          onClick={handleSend}
          disabled={disabled}
          className="bg-blue-600 text-white px-5 py-3 rounded-xl text-sm font-medium hover:bg-blue-700 disabled:opacity-50 transition-colors"
        >
          {t('common.send')}
        </button>
      </div>
    </div>
  );
}
