# CinemaAgent w Visual Studio 2026

Rozpakuj ZIP do nowego folderu. Rozwiązanie zawiera projekt React połączony z istniejącym agentem .NET oraz dotychczasowe projekty konsolowy i API danych.

## 1. Przygotuj narzędzia

- W **Visual Studio Installer** wybierz **Modyfikuj** i sprawdź, czy masz pakiet roboczy **ASP.NET i tworzenie aplikacji internetowych** (*ASP.NET and web development*).
- Zainstaluj **.NET 9 SDK**. Projekty mają ustawiony `net9.0`. Sprawdź `dotnet --list-sdks` i `dotnet --list-runtimes`. Wśród środowisk uruchomieniowych powinien być `Microsoft.AspNetCore.App 9.0.x`.
- Zainstaluj **Node.js 22.12 lub nowszy**. Zawiera npm. Sprawdź `node --version` i `npm.cmd --version`.
- Uruchom aplikację **Ollama** w Windows. W PowerShell użyj `ollama list`. Jeśli brakuje modelu, uruchom `ollama pull gemma4`. Jeśli w swoim projekcie używasz innego modelu z obsługą narzędzi, wpisz jego nazwę z `ollama list` w `CinemaAgent.Web/websettings.json` pod `Ollama:Model`.
- Do pobierania repertuaru przygotuj **Python 3.9 lub nowszy**. Sprawdź `py --version`. Jeśli Python jest dostępny jako `python`, używaj tego polecenia w miejsce `py`.

Po instalacji narzędzi otwórz nowy terminal, żeby odczytał zaktualizowaną zmienną `PATH`.

## 2. Przygotuj dane i zbuduj Reacta

W PowerShell przejdź do katalogu z `CinemaAgent.sln`. Polecenie poniżej zapisuje repertuar Warszawy do `data/kinowo/warszawa.json`. Jeśli masz już katalog z aktualnymi plikami ze scrapera, możesz je skopiować do `data/kinowo` albo wskazać ich położenie w `websettings.json` w polu `Data:LocalPath`.

```powershell
py .\Scripts\kinowo_scraper.py --city warszawa --output-dir .\data\kinowo
Set-Location .\CinemaAgent.Frontend
npm.cmd ci
npm.cmd run build
Set-Location ..
```

`npm.cmd ci` instaluje wersje zapisane w `package-lock.json`. `npm.cmd run build` sprawdza typy TypeScript i zapisuje aplikację w `CinemaAgent.Web/wwwroot`. W trybie lokalnym projekt webowy odczytuje pliki repertuaru z `../data/kinowo`, licząc ścieżkę od `CinemaAgent.Web`. Po ponownym pobraniu danych zrestartuj projekt webowy, żeby wczytał nowe pliki.

## 3. Uruchom w Visual Studio

1. Otwórz `CinemaAgent.sln`.
2. W **Eksploratorze rozwiązań** kliknij prawym przyciskiem projekt **CinemaAgent.Web** i wybierz **Ustaw jako projekt startowy** (*Set as Startup Project*).
3. Na pasku obok zielonego przycisku uruchamiania wybierz profil **CinemaAgent.Web**. Naciśnij **F5**.
4. Jeśli przeglądarka się nie otworzy, wejdź na [http://localhost:5095](http://localhost:5095).
5. Wybierz **Annę** i zapytaj „Poleć film w Warszawie na dziś wieczorem”. Jeśli na dziś brakuje seansów, zapytaj o jutro. Możesz potem zmienić profil, żeby zacząć nową rozmowę.

Z katalogu rozwiązania możesz też uruchomić projekt bezpośrednio w terminalu.

```powershell
dotnet run --project .\CinemaAgent.Web\CinemaAgent.Web.csproj
```

## 4. Edytuj frontend z podglądem na żywo

Zostaw `CinemaAgent.Web` uruchomiony w Visual Studio na porcie `5095`. W drugim terminalu, z katalogu rozwiązania, uruchom:

```powershell
Set-Location .\CinemaAgent.Frontend
npm.cmd run dev
```

Otwórz [http://localhost:5173](http://localhost:5173). To adres Vite, który odświeża stronę po zmianach w `src` i przekazuje zapytania `/api` do ASP.NET na porcie `5095`. Do codziennej edycji używaj portu `5173`. Aby zobaczyć zmiany pod adresem `5095`, ponownie wykonaj `npm.cmd run build`.

## Jak React jest podłączony do agenta

| Plik lub projekt | Rola |
| --- | --- |
| `CinemaAgent.Frontend/src/App.tsx` | Wybór profilu demonstracyjnego. |
| `CinemaAgent.Frontend/src/Chat.tsx` | Rozmowa, wybór miasta i stan oczekiwania na odpowiedź. |
| `CinemaAgent.Frontend/src/Recommendations.tsx` | Kafelki seansów i linki do biletów. Puste pole plakatu ma proporcje 2:3. |
| `CinemaAgent.Frontend/src/api.ts` | Wywołania HTTP z Reacta do projektu webowego. |
| `CinemaAgent.Web/Program.cs` i `ChatSessions.cs` | Endpointy, konfiguracja danych i modelu, historia rozmowy oraz uruchamianie `AgentLoop`. |
| `CinemaAgent/Tools/RecommendationTools.cs` | Narzędzie `show_recommendations`. Sprawdza identyfikatory i układa kafelki w kolejności wybranej przez agenta. |

1. React pobiera profile z `GET /api/profiles`. Kliknięcie profilu wywołuje `POST /api/sessions`. Serwer wiąże profil z identyfikatorem rozmowy, który zwraca do Reacta.
2. React wysyła pytanie, identyfikator rozmowy i opcjonalnie miasto do `POST /api/chat`. Serwer wywołuje istniejący `AgentLoop` dla tego profilu.
3. `get_screenings` pobiera repertuar. Kiedy agent chce pokazać konkretne wyniki, wywołuje `show_recommendations` z identyfikatorami filmów i referencjami seansów zwróconymi w tej turze. Instrukcje tego kroku są w `film-recommendation` i `screening-search`.
4. Serwer odsyła `answer` oraz `cards`. React wyświetla tekst czatu i kafelki z dwóch pól tej samej odpowiedzi. Jeśli agent dopytuje lub nie ma seansów, lista kart jest pusta.

Sesja demonstracyjna działa w pamięci serwera przez 30 minut bez aktywności. Zmiana profilu, odświeżenie strony i restart serwera pozwalają rozpocząć nową rozmowę. Na etapie dodawania logowania serwer powinien wybrać profil na podstawie uwierzytelnionego konta, a kod odpowiedzialny za rozmowę może nadal przyjmować ten sam model `UserProfile`.

## Gdy masz już Redis albo API repertuaru

W `CinemaAgent.Web/websettings.json` ustaw `Data:Mode` na `Redis` i dodaj `Redis:ConnectionString`, żeby projekt webowy czytał z istniejącego Redisa. Standardowa ścieżka z plikiem JSON korzysta z `Data:Mode` ustawionego na `Local`.

Jeśli agent ma pobierać dane przez `CinemaAgent.Api`, ustaw `Data:Mode` na `Api` i uruchom także `CinemaAgent.Api`. `CinemaApi:BaseUrl` ma wskazywać adres tego procesu. `CinemaApi:Key` przechowuj w sekretach projektu webowego. Poniższe polecenia uruchom z katalogu rozwiązania, podstawiając adres i aktualny klucz z konfiguracji API.

```powershell
dotnet user-secrets set "CinemaApi:BaseUrl" "http://localhost:<port-api>" --project .\CinemaAgent.Web
dotnet user-secrets set "CinemaApi:Key" "<klucz-z-konfiguracji-api>" --project .\CinemaAgent.Web
```

## Gdy coś się nie uruchamia

| Objaw | Co sprawdzić |
| --- | --- |
| Na `5095` pojawia się komunikat o `npm run build`. | W katalogu `CinemaAgent.Frontend` wykonaj `npm.cmd ci` i `npm.cmd run build`. Potem ponownie uruchom serwer webowy. |
| Profile się nie wczytują pod `5173`. | Sprawdź, czy `CinemaAgent.Web` działa pod `5095` i czy otwiera się `http://localhost:5095/api/profiles`. |
| Czat zgłasza brak repertuaru. | Sprawdź `Data:Mode`, ścieżkę `Data:LocalPath` oraz obecność pliku `warszawa.json`. |
| Czat odpowiada, ale nie znajduje seansów. | Pobierz świeże dane i zrestartuj serwer. Jeśli pobrałaś tylko Warszawę, wybierz Annę lub Olę albo ustaw miasto Warszawa. Domyślne miasto Piotra to Biłgoraj. |
| Agent jest niedostępny. | Uruchom Ollamę, sprawdź `ollama list` i ustaw zgodną nazwę w `Ollama:Model`. Szczegóły błędu są w wyjściu projektu webowego. |
| Model odpowiada tekstem, ale pomija kafelki mimo znalezionych seansów. | Sprawdź, czy używany model obsługuje wywołania narzędzi. Możesz tymczasowo ustawić `Agent:Debug` na `true` w konfiguracji webowej i sprawdzić, czy model wywołał `show_recommendations`. |

Dokumentacja instalacji i uruchamiania jest dostępna w [Microsoft Learn dla .NET na Windows](https://learn.microsoft.com/dotnet/core/install/windows?tabs=net90), [dokumentacji Visual Studio](https://learn.microsoft.com/visualstudio/ide/how-to-set-multiple-startup-projects), [Vite](https://vite.dev/guide/) i [Ollamie dla Windows](https://github.com/ollama/ollama/blob/main/docs/windows.mdx).
