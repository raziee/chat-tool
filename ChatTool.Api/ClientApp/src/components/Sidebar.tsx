import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { api } from '../services/api';
import { useAuthStore, useChatStore } from '../store';

export function Sidebar() {
  const { t } = useTranslation();
  const logout = useAuthStore((s) => s.logout);
  const email = useAuthStore((s) => s.email);
  const { sessions, activeSessionId, setActiveSession, deleteSession } = useChatStore();

  const formatDate = (date: string) =>
    new Intl.DateTimeFormat('fa-IR', { month: 'short', day: 'numeric' }).format(new Date(date));

  const handleSelect = async (id: string) => {
    const session = await api.sessions.get(id);
    setActiveSession(session);
  };

  return (
    <aside className="w-72 bg-gray-900 text-white flex flex-col h-full">
      <div className="p-4 border-b border-gray-700">
        <h1 className="text-lg font-bold">{t('common.appName')}</h1>
        <p className="text-xs text-gray-400 mt-1 truncate">{email}</p>
      </div>

      <div className="p-3">
        <Link
          to="/"
          onClick={() => useChatStore.getState().setActiveSession(null)}
          className="block w-full text-center bg-blue-600 hover:bg-blue-700 text-white rounded-lg py-2 text-sm font-medium transition-colors"
        >
          + {t('common.newChat')}
        </Link>
      </div>

      <div className="flex-1 overflow-y-auto px-2">
        {sessions.length === 0 ? (
          <p className="text-gray-500 text-sm text-center py-8">{t('chat.emptySessions')}</p>
        ) : (
          sessions.map((session) => (
            <div
              key={session.id}
              className={`group flex items-center gap-1 mb-1 rounded-lg ${
                activeSessionId === session.id ? 'bg-gray-700' : 'hover:bg-gray-800'
              }`}
            >
              <button
                type="button"
                onClick={() => handleSelect(session.id)}
                className="flex-1 text-right px-3 py-2 text-sm truncate"
              >
                <span className="block truncate">{session.title}</span>
                <span className="text-xs text-gray-400">{formatDate(session.updatedAt)}</span>
              </button>
              <button
                type="button"
                onClick={() => deleteSession(session.id)}
                className="opacity-0 group-hover:opacity-100 px-2 py-2 text-gray-400 hover:text-red-400 text-xs"
                title={t('chat.deleteSession')}
              >
                ✕
              </button>
            </div>
          ))
        )}
      </div>

      <div className="p-3 border-t border-gray-700">
        <button
          type="button"
          onClick={logout}
          className="w-full text-sm text-gray-300 hover:text-white py-2 rounded-lg hover:bg-gray-800 transition-colors"
        >
          {t('common.logout')}
        </button>
      </div>
    </aside>
  );
}
