# CinemaAgent w Visual Studio 2026

Rozpakuj ZIP. Wszystkie polecenia zaczynaj w folderze `src`, w którym znajduje się `CinemaAgent.sln`. Frontend w React obsługuje konta, profile, grupy i rozmowy z agentem. Korzysta z tego samego `CinemaAgent.Api` i tej samej bazy kont co tryb konsolowy `--app`.

## 1. Przygotuj narzędzia

- Visual Studio z pakietem roboczym **ASP.NET i tworzenie aplikacji internetowych** oraz **.NET 9 SDK**.
- **Node.js 22.12 lub nowszy** z npm oraz **Python 3.9 lub nowszy** do pobrania repertuaru.
- **Ollama** z modelem ustawionym w `CinemaAgent.Web/websettings.json` w polu `Ollama:Model`. Domyślną nazwę `gemma4:latest` sprawdzisz przez `ollama list`. Jeśli brakuje modelu, uruchom `ollama pull gemma4`.
- **Docker Desktop**, jeśli uruchamiasz PostgreSQL i Redis z dołączonego `docker-compose.yaml`. Możesz też wskazać istniejące instancje.

## 2. Uruchom API kont i repertuar

Jeśli masz działające `CinemaAgent.Api` z trybu konsolowego, użyj jego adresu w `CinemaAgent.Web/websettings.json` w polu `CinemaApi:BaseUrl`. Frontend skorzysta z dotychczasowych kont i grup. Domyślna konfiguracja wskazuje `http://localhost:5237`, czyli profil `http` projektu `CinemaAgent.Api`.

Przy pierwszym uruchomieniu utwórz plik `src/.env` z wpisem `POSTGRES_PASSWORD=twoje_lokalne_haslo`. Jeśli masz już bazę w Dockerze, wpisz jej istniejące hasło. Z katalogu `src` wykonaj poniższe polecenia, podstawiając to samo hasło w connection stringu.

```powershell
docker compose up -d
dotnet user-secrets set "ConnectionStrings:Db" "Host=localhost;Port=5432;Database=cinema;Username=cinema;Password=twoje_lokalne_haslo" --project .\CinemaAgent.Api
py .\run.py --fetch --redis --city warszawa
```

W osobnym terminalu uruchom API i zostaw je włączone.

```powershell
dotnet run --project .\CinemaAgent.Api --launch-profile http
```

Projekt API tworzy tabele kont przy pierwszym starcie. Jego dostępność sprawdzisz pod [http://localhost:5237/health](http://localhost:5237/health). Domyślnie `CinemaAgent.Web` czyta repertuar bezpośrednio z lokalnego Redisa. Przeglądarka wysyła żądania wyłącznie do projektu webowego. Logowanie w API i token konta obsługuje projekt webowy po stronie serwera.

## 3. Zbuduj i uruchom frontend

```powershell
Set-Location .\CinemaAgent.Frontend
npm.cmd ci
npm.cmd run build
Set-Location ..
```

1. Otwórz `CinemaAgent.sln`.
2. W Eksploratorze rozwiązań kliknij prawym przyciskiem **CinemaAgent.Web** i wybierz **Ustaw jako projekt startowy**.
3. Wybierz profil uruchamiania **CinemaAgent.Web** obok zielonego przycisku i naciśnij **F5**.
4. Otwórz [http://localhost:5095](http://localhost:5095), zaloguj się lub utwórz konto. Przy pierwszym logowaniu uzupełnij imię i datę urodzenia. Miasto, gatunki, napisy i pozostałe preferencje możesz później zmienić w **Mój profil**.
5. Wybierz **Rozmowa osobista** albo przejdź do **Moje grupy**. Możesz utworzyć grupę, skopiować kod zaproszenia lub dołączyć, korzystając z kodu. **Profil grupy** pokazuje podsumowanie zapisanych preferencji członków. **Rozmowa grupowa** otwiera czat w tym kontekście.

Przez **Demo** wybierzesz profil Anny, Piotra lub Oli. W trybie demonstracyjnym do rozmowy wystarczy Ollama i źródło repertuaru. Przycisk **Panel** w rozmowie konta wraca do panelu. Wybranie profilu rozmowy tworzy nowy czat.

## Motywy i edycja frontendu

Przycisk słońca lub księżyca w nagłówku przełącza jasny i ciemny motyw. Wybór zapamiętuje przeglądarka, również po odświeżeniu i wylogowaniu.

Obie palety są w `CinemaAgent.Frontend/src/theme.css`. Blok `:root` ustawia ciemny motyw, a `:root[data-theme='light']` ustawia jasny. `--accent`, `--accent-hover` i `--on-accent` kontrolują różowe wyróżnienia, stan najechania i kolor tekstu na wyróżnionym tle. Pozostałe zmienne opisują tła, tekst, obramowania i awatary.

Podczas edycji wystartuj `npm.cmd run dev` w `CinemaAgent.Frontend` i otwórz [http://localhost:5173](http://localhost:5173). Projekt `CinemaAgent.Web` powinien nadal działać na `5095`. Vite przekazuje do niego zapytania `/api`. Aby odświeżyć wersję serwowaną pod `5095`, ponownie wykonaj `npm.cmd run build`.

## Alternatywne źródła repertuaru

Ustawień repertuaru i kont używa ten sam projekt webowy, ale możesz skonfigurować je niezależnie.

| `Data:Mode` w `CinemaAgent.Web/websettings.json` | Konfiguracja |
| --- | --- |
| `Redis` | Domyślny tryb. Adres połączenia ustawisz przez `Redis:ConnectionString` lub istniejące `Data:ConnectionString`. |
| `Local` | Ustaw `Data:LocalPath` na `../data/kinowo`. Z `src` pobierz dane przez `py .\Scripts\kinowo_scraper.py --city warszawa --output-dir .\data\kinowo`. Po aktualizacji plików zrestartuj projekt webowy. |
| `Api` | Ustaw `CinemaApi:BaseUrl` na adres uruchomionego API. Skonfiguruj `Api:Key` dla `CinemaAgent.Api` i ten sam klucz jako `CinemaApi:Key` dla `CinemaAgent.Web`, korzystając z `dotnet user-secrets set`. Klucz służy wyłącznie do odczytu repertuaru przez API. |

## Gdy coś się nie uruchamia

| Objaw | Co sprawdzić |
| --- | --- |
| Na `5095` pojawia się komunikat o `npm run build`. | W katalogu `CinemaAgent.Frontend` wykonaj `npm.cmd ci`, a następnie `npm.cmd run build`. |
| Logowanie lub grupy zgłaszają niedostępne API. | Sprawdź endpoint `/health`, konfigurację `CinemaApi:BaseUrl`, PostgreSQL i sekrety projektu `CinemaAgent.Api`. |
| Agent jest niedostępny. | Sprawdź Ollamę, nazwę modelu i `Data:Mode` w `websettings.json`. |
| Brak seansów w wybranym mieście. | Odśwież repertuar i sprawdź miasto oraz datę. Przy danych wyłącznie z Warszawy możesz zmienić miasto w nagłówku czatu. |
| Agent odpowiada tekstem, ale pomija kafelki. | Sprawdź, czy model obsługuje wywołania narzędzi. `Agent:Debug` w konfiguracji webowej pomaga sprawdzić wywołania `get_screenings` i `show_recommendations`. |
