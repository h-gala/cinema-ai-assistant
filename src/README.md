# CinemaAgent – asystent AI do repertuaru kin

Odpowiada po polsku na pytania o seanse w polskich kinach i uwzględnia profil użytkownika. Lokalny model (Ollama) wywołuje narzędzia, a aplikacja je waliduje i wykonuje.

| Element | Rola |
|---|---|
| `CinemaAgent` | agent w konsoli |
| `CinemaAgent.Api` | konta, grupy i dostęp do danych kinowych |
| `CinemaAgent.Core` | dostęp do danych i łączenie preferencji |
| `run.py`, `Scripts/` | pobieranie i czyszczenie danych |
| Redis | filmy i seanse |
| PostgreSQL | konta, profile, grupy |


[Instrukcja uruchomienia panelu React w Visual Studio](URUCHOMIENIE.md) obejmuje logowanie, profile, grupy i konfigurację motywu.

## Interfejs webowy

Ekran wyboru profilu, czat i kafelki seansów uruchomisz z projektu `CinemaAgent.Web`. Kroki dla Windows i Visual Studio 2026 znajdziesz w [instrukcji uruchomienia](URUCHOMIENIE.md).

## Interfejs webowy

Ekran wyboru profilu, czat i kafelki seansów uruchomisz z projektu `CinemaAgent.Web`. Kroki dla Windows i Visual Studio 2026 znajdziesz w [instrukcji uruchomienia](URUCHOMIENIE.md).

## Wymagania

- .NET SDK 9
- [Ollama](https://ollama.com) z modelem: `ollama pull gemma4`
- Python 3.9+ (zalecany 3.12)
- Docker Desktop (niepotrzebny w trybie bez Redisa i kont)

**Wszystkie komendy uruchamiaj w folderze `src`.** Przykłady są dla PowerShella.

## Najprostszy start (bez Dockera i kont)

```powershell
python run.py --fetch --city warszawa --output-dir data/kinowo
dotnet run --project CinemaAgent -- --user anna --data data/kinowo
```

Wpisz pytanie, np. „Co grają dzisiaj wieczorem?”. Pusta linia lub `exit` kończy.

To samo w aplikacji z menu (wybierz **Tryb demo**, potem **Rozmowa z asystentem**):

```powershell
$env:Data__LocalPath = "data/kinowo"
dotnet run --project CinemaAgent -- --app
```

## Pełny start (z kontami)

### 1. Bazy danych

Utwórz plik `src/.env` (nie dodawaj go do repozytorium):

```
POSTGRES_PASSWORD=twoje_haslo
```

Uruchom Docker Desktop, a potem:

```powershell
docker compose up -d
```

Można też uruchomić tylko jedną bazę: `docker compose up -d redis` lub `postgres`.

### 2. Dane o seansach

```powershell
python run.py --fetch --redis --city warszawa
```

Bez `--city` pobierane są wszystkie miasta (trwa to znacznie dłużej).

### 3. Sekrety (jednorazowo)

Hasło musi być takie jak w `.env`, a klucz API wymyśl sam.

```powershell
dotnet user-secrets set "ConnectionStrings:Db" "Host=localhost;Port=5432;Database=cinema;Username=cinema;Password=twoje_haslo" --project CinemaAgent.Api
dotnet user-secrets set "ConnectionStrings:Redis" "127.0.0.1:6379" --project CinemaAgent.Api
dotnet user-secrets set "Api:Key" "twoj-dlugi-klucz" --project CinemaAgent.Api

dotnet user-secrets init --project CinemaAgent
dotnet user-secrets set "CinemaApi:Key" "twoj-dlugi-klucz" --project CinemaAgent
dotnet user-secrets set "CinemaApi:BaseUrl" "http://localhost:5080" --project CinemaAgent
```

### 4. API (osobny terminal, zostaw otwarty)

```powershell
dotnet run --project CinemaAgent.Api --urls http://localhost:5080
```

Tabele w Postgresie tworzą się same przy starcie.

### 5. Agent

```powershell
# pierwsze uruchomienie: założenie konta i profilu
dotnet run --project CinemaAgent -- --api --api-url http://localhost:5080 --register

# kolejne uruchomienia
dotnet run --project CinemaAgent -- --api --api-url http://localhost:5080 --email ty@example.com
```

Albo w aplikacji z menu (adres API pobierany z `CinemaApi:BaseUrl`): `dotnet run --project CinemaAgent -- --app`, a w menu **Zarejestruj się** lub **Zaloguj się**.

## Ręczne testy API: `test.http`

Plik `src/test.http` to zestaw zapytań HTTP, które sprawdzają konto i profil w API. Nie są to testy automatyczne: odpowiedzi oceniasz sam.

**Uruchomienie:**

1. Włącz bazy i API (kroki 1, 3 i 4 pełnego startu).
2. W VS Code zainstaluj rozszerzenie **REST Client** (Huachao Mao). Plik używa jego składni.
3. Otwórz `test.http` i klikaj **Send Request** po kolei.

| Zapytanie | Co robi | Oczekiwany wynik |
|---|---|---|
| 1. Rejestracja | tworzy konto testowe | `200`, a przy powtórce `409` |
| 2. Logowanie | pobiera token | `200` i `accessToken` |
| 3. Zapis profilu | zapisuje preferencje | `204` |
| 4. Odczyt profilu | zwraca zapisane dane | `200` |

**Jak to działa:** `###` oddziela zapytania, a `@url` to adres API. Linia `# @name login` nadaje nazwę logowaniu, z którego odpowiedzi `@token` bierze `accessToken`. Tokenu nie trzeba kopiować, ale logowanie musi być wykonane przed zapytaniami 3 i 4.

Test zapisuje prawdziwe dane w lokalnej bazie (konto `anna@example.com`). Nie obejmuje grup ani danych kinowych.

## Skrypty

Uruchamiaj je przez `run.py`. Przy pierwszym uruchomieniu tworzy on środowisko `src/.venv`, a przy każdym sprawdza zależności z `requirements.txt`, więc nie musisz instalować ich ręcznie. Pierwszy argument wybiera skrypt, reszta jest przekazywana dalej.

### Pobieranie: `--fetch` (`Scripts/kinowo_scraper.py`)

```powershell
python run.py --fetch                                   # wszystkie miasta do Redisa
python run.py --fetch --city krakow                     # jedno miasto do Redisa
python run.py --fetch --output-dir data/kinowo          # wszystkie miasta do plików
python run.py --fetch --city krakow -o data/krakow.json # jedno miasto do jednego pliku
```

- Wybierz najwyżej jedną z opcji `--redis` (domyślna), `--output-dir`, `-o`. Bez `--city` opcja `-o` pobiera Warszawę.
- Przy wielu miastach skrypt robi 2 s przerwy między stronami i przerywa po błędzie `403` lub `429`.
- W Redisie repertuar wygasa o północy po dniu seansu. Filmy żyją co najmniej 7 dni (i do 2 dni po ostatnim seansie).
- Raz zapisany opis filmu (także oceny) nie jest nadpisywany, dopóki nie wygaśnie.
- Warianty tego samego filmu (np. pokazy „Kino Konesera”) są łączone, gdy dane to potwierdzają.

### Czyszczenie: `--clear` (`Scripts/clear_kinowo_redis.py`)

```powershell
python run.py --clear
```

**Uwaga:** usuwa bez pytania **wszystkie klucze** z wybranej bazy Redisa, także niezwiązane z Kinowo. Nie dotyka PostgreSQL.

Oba skrypty łączą się domyślnie z `redis://127.0.0.1:6379/0`. Inny adres ustawisz zmienną `REDIS_URL`; nie zmienia ona konfiguracji agenta ani API.

## Uruchamianie agenta

Są dwa tryby.

**Aplikacja z menu** (konta, grupy, przełączanie trybów): jedna flaga `--app`, resztę ustawia konfiguracja (patrz niżej).

```powershell
dotnet run --project CinemaAgent -- --app
```

Start: zaloguj się, zarejestruj się, tryb demo (profile `anna`, `piotr`, `ola`) lub zakończ. Po zalogowaniu: rozmowa z asystentem, zmiana profilu rozmowy (osobisty lub grupa), utworzenie grupy, dołączenie po kodzie, lista grup z kodami i wylogowanie. Rozmowa jest zapamiętana, dopóki nie zmienisz profilu rozmowy.

**Tryb klasyczny** (argumenty, bez menu):

| Argument | Znaczenie |
|---|---|
| `--api`, `--api-url <adres>` | dane przez API |
| `--register` | nowe konto (wymaga `--api`) |
| `--email <adres>` | logowanie (wymaga `--api`) |
| `--create-group "<nazwa>"` | tworzy grupę i wypisuje kod zaproszenia (wymaga konta) |
| `--join-group <kod>` | dołącza do grupy po kodzie |
| `--group <nazwa lub id>` | rozmowa na profilu grupy zamiast osobistym |
| `--user <id>` | profil demo: `anna` (domyślny), `piotr`, `ola` |
| `--data <ścieżka>` | dane z plików JSON; ma pierwszeństwo przed `--api` |
| `--model <nazwa>` | inny model Ollamy z obsługą narzędzi |
| `--ask "<pytanie>"` | jedno pytanie i koniec |

Bez `--api` i `--data` agent czyta bezpośrednio z Redisa. W trybie `--app` odpowiednikami argumentów są klucze konfiguracji: `Ollama:Model`, `Data:LocalPath`, `CinemaApi:BaseUrl` i `CinemaApi:Key`.

## Konfiguracja

`CinemaAgent/appsettings.json`, user-secrets lub zmienne środowiskowe (np. `Ollama__Model`).

| Klucz | Domyślnie | Opis |
|---|---|---|
| `Ollama:Endpoint` | `http://localhost:11434` | adres Ollamy |
| `Ollama:Model` | `gemma4` | model |
| `Ollama:NumCtx` | `16384` | okno kontekstu |
| `Agent:MaxIterations` | `6` | limit wywołań w pętli |
| `Agent:TimeoutSeconds` | `1800` | limit czasu odpowiedzi |
| `Agent:Temperature` / `Agent:Seed` | `0` / `42` | powtarzalność |
| `Agent:Now` | `null` | sztuczny czas, np. dla starych danych |
| `Agent:Debug` | `true` | log wywołań narzędzi |
| `Agent:EnforceAgeRating` | `true` | filtr wiekowy |
| `Data:LocalPath` | `null` | dane z plików JSON (ma pierwszeństwo) |
| `CinemaApi:BaseUrl`, `CinemaApi:Key` | `null` | adres i klucz API: włączają konta, grupy i dane przez API |
| `Redis:ConnectionString` | `127.0.0.1:6379` | Redis bezpośrednio, gdy nie ustawiono API ani plików |

## Jak działa profil

- Miasto z profilu jest domyślnym filtrem wyszukiwania.
- Niechciane gatunki są ukrywane, dopóki o nie nie poprosisz lub nie podasz tytułu.
- Filtr wiekowy ukrywa filmy powyżej wieku użytkownika oraz bez rozpoznanej kategorii. Wiek jest deklarowany, nie weryfikowany.
- Profil trafia do promptu modelu.

Skille agenta leżą w `CinemaAgent/Skills/<id>/SKILL.md`. Nowy skill trzeba też dopisać w `Agent/SkillTools.cs`.

## Grupy

Grupa łączy profile członków, a agent szuka seansu odpowiedniego dla wszystkich. Wymaga kont (API).

1. Osoba 1: **Utwórz grupę** (`--create-group`) i przekaż znajomym wypisany kod.
2. Pozostałe osoby (z wypełnionym profilem): **Dołącz do grupy** (`--join-group`).
3. Dowolny członek: **Zmień profil rozmowy** (`--group`), wybiera grupę, a potem rozmawia z asystentem.

- Wyklucza gatunki niechciane przez **kogokolwiek**, a lubiane łączy tak, by nikt nie był mocno poszkodowany.
- Filtr wiekowy używa wieku **najmłodszej osoby**, a miasto jest najczęstsze w grupie.
- Agent nie widzi, kto co lubi, tylko wynik zbiorczy. W dwuosobowej grupie da się go jednak częściowo odgadnąć.
- Kod zaproszenia daje dostęp do grupy, więc udostępniaj go ostrożnie.

## Struktura aplikacji

`CinemaAgent/App/`: logika aplikacji z menu oddzielona od interfejsu. `IAppUi` to wszystko, czego wymaga od UI (konsola: `ConsoleUi`). Tryby pracy to klasy `IMode` w `App/Modes/`: nowy tryb to nowa klasa i wpis w `AppBootstrap`.

Inne interfejsy (np. webowy) mogą użyć tych samych klocków: `AccountClient` i `GroupClient` (komunikacja z API), `ProfileMapper`, `IChatSessionFactory` (rozmowa).

## Najczęstsze problemy

| Objaw | Rozwiązanie |
|---|---|
| błąd `dockerDesktopLinuxEngine` | uruchom Docker Desktop |
| `Serwer nie obsługuje JSON.GET` | użyj Redis 8 (`redis:8`) |
| brak wyników | sprawdź miasto i daty danych: `docker compose exec redis redis-cli DBSIZE` |
| `401` z API | sprawdź token lub zgodność `Api:Key` i `CinemaApi:Key` |
| `429` przy logowaniu | odczekaj minutę |
| złe hasło do Postgresa | zmiana `.env` nie zmienia hasła w istniejącej bazie |

## Ograniczenia

Panel webowy pozwala edytować profil po rejestracji. Brakuje wychodzenia z grupy i jej usuwania, resetu hasła, usuwania konta i odświeżania tokenu. Konfiguracja służy do pracy lokalnej, nie do publicznego wdrożenia.