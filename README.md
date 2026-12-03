<div align="center">

# Case Battle Helper

Мониторинг и анализ ленты дропов `case-battle.ac` в реальном времени для Windows.

[![.NET 8.0](https://img.shields.io/badge/.NET-8.0-512BD4?style=flat-square&logo=dotnet)](https://dotnet.microsoft.com/download/dotnet/8.0)
[![Platform](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-0078D6?style=flat-square&logo=windows)](https://github.com/wesiks/case-battle-helper)
[![License: MIT](https://img.shields.io/badge/License-MIT-2ea44f?style=flat-square)](LICENSE)

</div>

---

## Что умеет приложение

- **Лента дропов в реальном времени** — отображает выпадающие предметы с иконками, ценой и пометкой крупных множителей (`×3.0+`).
- **Скоринг активности (`0–100`)** — оценивает текущую фазу ленты по динамике цен, доле крупных множителей, сериям просадок и всплесков, а также темпу открытий.
- **Локальная работа** — подключается напрямую к потоку данных без сторонних серверов и автоматически переподключается при обрыве связи.

---

## Как читать показатели

### Уровни сигнала (`SCORE`)

При запуске приложению нужно накопить первые **10 дропов**, после чего оно начинает рассчитывать статус:

| Уровень | Балл | Значение |
| :--- | :---: | :--- |
| **FIRE** | `75–100` | Пик активности — всплеск множителей и дорогих дропов |
| **HOT** | `55–74` | Лента разогрета — повышенная активность |
| **WARM** | `35–54` | Спокойный фон или лёгкий разогрев |
| **COLD** | `0–34` | Слабая фаза или набор стартовой выборки |

### Цветовые категории дропов

Карточки в ленте и строки в журнале `ACTIVITY` подсвечиваются по стоимости предмета:

`<50₽` · `50–200₽` · `200–500₽` · `500–1500₽` · `1500–5000₽` · `5000₽+`

---

## Системные требования

- **ОС:** Windows 10 / Windows 11 (64-bit)
- **Среда выполнения:** [.NET 8.0 Desktop Runtime (x64)](https://dotnet.microsoft.com/en-us/download/dotnet/8.0) *(не требуется при публикации в режиме `--self-contained true`)*

---

## Запуск и сборка

```bash
git clone https://github.com/wesiks/case-battle-helper.git
cd case-battle-helper

# Сборка и запуск
dotnet run -c Release
```

### Сборка одного `.exe` файла

С требованием установленного .NET 8.0 Desktop Runtime:

```bash
dotnet publish -c Release -r win-x64 -p:PublishSingleFile=true --self-contained false -o ./publish
```

Полностью автономный `.exe` (без необходимости устанавливать .NET на целевом ПК):

```bash
dotnet publish -c Release -r win-x64 -p:PublishSingleFile=true --self-contained true -o ./publish
```

---

## Лицензия

[MIT](LICENSE)
