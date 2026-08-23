# ابزار گفتگو با AI / AI Chat Tool

یک پروژه واحد ASP.NET Core که React SPA را هم host می‌کند.

A single ASP.NET Core app that hosts the React SPA and API together.

## ساختار / Structure

```
chat-tool/
├── ChatTool.sln
├── ChatTool.Api/           # API + static SPA (wwwroot)
│   └── ClientApp/          # React + Vite + TypeScript
├── ChatTool.Core/
├── ChatTool.Infrastructure/
└── docker/
```

## امکانات / Features

- گفتگوی streaming با AI
- چند ارائه‌دهنده: OpenAI، Anthropic، OpenRouter، Ollama، LM Studio
- احراز هویت JWT
- مدیریت sessionهای متعدد
- آپلود فایل، System prompt
- رابط فارسی RTL با فونت Vazirmatn
- یک Docker image / یک پورت

## Tech Stack

| Layer | Technology |
|-------|-----------|
| Host | ASP.NET Core 9 Minimal API |
| UI | React 19, Vite, TypeScript, Tailwind (در ClientApp) |
| Data | EF Core + SQLite |
| Auth | JWT Bearer |

## پیش‌نیازها

- .NET 9 SDK
- Node.js 20+
- Docker (اختیاری)

## اجرای محلی (توسعه)

دو ترمینال — Vite با proxy به API:

```bash
# ترمینال ۱ — API
cd ChatTool.Api
dotnet run
# http://localhost:5000

# ترمینال ۲ — React hot-reload
cd ChatTool.Api/ClientApp
npm install
npm run dev
# http://localhost:5173  (proxy /api → :5000)
```

## اجرای Production (یک پروسس)

```bash
cd ChatTool.Api/ClientApp && npm ci && npm run build
cd ../.. && dotnet run --project ChatTool.Api --configuration Release /p:SkipSpaBuild=true
# یا:
dotnet publish ChatTool.Api -c Release -o ./publish
# سپس API + SPA روی یک URL
```

## Docker

```bash
cp .env.example .env
docker compose up -d --build
# http://localhost:3000  — API و UI با هم
```

## تنظیمات AI (`ChatTool.Api/appsettings.json`)

فقط **یک** ارائه‌دهنده فعال است:

```json
"Ai": {
  "Provider": "lmstudio",
  "Model": "",
  "ApiKey": "",
  "BaseUrl": "http://localhost:1234/v1"
}
```

| فیلد | توضیح |
|------|--------|
| `Provider` | `openai` / `anthropic` / `openrouter` / `ollama` / `lmstudio` |
| `Model` | مدل پیش‌فرض (خالی = اولین مدل از لیست) |
| `ApiKey` | برای openai / anthropic / openrouter |
| `BaseUrl` | برای ollama / lmstudio |

صفحه تنظیمات UI حذف شده؛ تغییر provider فقط از طریق `appsettings.json` است.

## License

MIT
