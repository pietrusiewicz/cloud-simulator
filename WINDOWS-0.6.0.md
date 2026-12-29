# Cloud Simulator 0.6.0 • przewodnik po wersji lokalnej

## Nawigacja od wersji 0.6.1

- Kliknij logo, żeby wrócić do przeglądu, albo przycisk z trzema kreskami, żeby ukryć lub pokazać menu usług.
- Naciśnij **Ctrl+K** poza konsolą gościa. Wpisz nazwę usługi, nazwę maszyny lub przydzielony adres IP. Strzałkami wybierz wynik i zatwierdź Enterem. Esc zamyka wyniki.
- Kliknij region w górnym pasku lub **Compartment** pod nim, żeby ustawić lokalizację nowych zasobów. Tabele nadal obejmują wszystkie regiony. Wpisz nazwę regionu w polu **Filtruj**, jeśli znajduje się w wierszach danej tabeli.
- Kliknij nazwę motywu w prawym górnym rogu, aby przełączyć KP Light i KP Dark. Przełącznik trybu pracy pozostał na górze lewego menu.

## Pierwsza sieć

1. Wybierz **Laboratorium**. Wejdź w **Przegląd → Zmień lokalizację**. Ustaw domyślny region, domenę dostępności i compartment. Nowy compartment utworzysz w **Lokalizacjach**. Regiony są lokalnymi etykietami symulatora. Nie powstają płatne zasoby.
2. Przygotuj dwie maszyny CirrOS. W kreatorze wyłącz start po utworzeniu. Do szybkiego ćwiczenia wystarczą po 512 MiB RAM. Maszyny z wcześniejszych wersji domyślnie należą do Warszawy, AD-1 i projektu Domyślny. Przeniesiesz je w **Lokalizacjach** po zatrzymaniu i odłączeniu sieci oraz woluminów.
3. W **Sieci VCN** utwórz sieć o zakresie `10.20.0.0/16`. Dodaj podsieć publiczną frontend `10.20.1.0/24` i prywatną backend `10.20.2.0/24`.
4. Kliknij **Podłącz VM** i przypisz po jednej maszynie do każdej podsieci. Puste pole IP wybiera pierwszy dostępny adres. W tym przykładzie będą to `10.20.1.2` i `10.20.2.2`. Pierwszy adres hosta jest bramą. System gościa musi korzystać z DHCP.
5. Otwórz **Bramy i trasy**. Utwórz trasę frontend → backend oraz backend → frontend. Komunikacja pomiędzy osobnymi VCN jest izolowana. Nie ma połączeń z siecią LAN komputera.
6. W **Zaporze** zezwól na wyjście ICMP w frontend i wejście ICMP w backend. Domyślna decyzja dla nowego połączenia to blokada. Dla usługi SSH wykonaj te same kroki z protokołem TCP i portem 22.
7. Uruchom maszyny. **Test trasy** sprawdza konfigurację, również dla wyłączonych maszyn. Aby sprawdzić właściwy ruch, w konsoli frontend wykonaj `ping -c 3 10.20.2.2`. Jeśli serwer SSH działa, użyj `ssh cirros@10.20.2.2`. Logowanie zależy od konfiguracji gościa. Program nie dodaje kont ani kluczy.
8. W **Topologii** kliknij maszynę, aby zobaczyć adres, stan i liczniki. Kliknięcie podsieci pokazuje trasy. **Monitorowanie → Odśwież** aktualizuje liczniki od uruchomienia VM. Usuń jedną trasę i sprawdź, dlaczego ping przestał działać. Odtwórz ją i powtórz próbę.

### Granice symulacji

Wirtualny przełącznik obsługuje jedną kartę na maszynę, prywatne podsieci IPv4 od /8 do /29, ARP, DHCP, ICMP echo oraz niefragmentowany TCP i UDP. Reguły dotyczą podsieci i portu docelowego. Stan odpowiedzi wygasa po dwóch minutach i jest czyszczony po zapisie konfiguracji. Sieć służy ćwiczeniom z zaufanymi maszynami. Nie zastępuje produkcyjnej zapory. Internet Gateway dla publicznej podsieci i NAT dla prywatnej modelują decyzję o wyjściu w diagnostyce. Żadna z tych bram nie przesyła ruchu do internetu. Maszyny bez przypisanej VCN zachowują dotychczasowe ustawienia sieci.

## Dyski i obiekty

- **Woluminy** tworzą osobne dyski QCOW2. Maszyna musi być wyłączona, a lokalizacja i compartment zgodne. Po podłączeniu system gościa zobaczy dodatkowe urządzenie VirtIO. Przed przygotowaniem dysku sprawdź jego nazwę i rozmiar w systemie gościa.
- **Migawki** przechowują pełną kopię pliku wyłączonego dysku. Przygotuj wystarczająco dużo miejsca. Podczas kopiowania dużych plików okno może chwilowo nie odpowiadać. Przywracanie podmienia dysk źródłowy, a jego poprzednią zawartość zachowuje jako plik z rozszerzeniem .bak. Kolejne przywrócenie zastępuje tę kopię. Klon jest niezależnym woluminem w bieżącej lokalizacji.
- **Object Storage** pozwala lokalnie kopiować, pobierać i usuwać pliki w bucketach. Nie udostępnia publicznego API. Bucket musi być pusty przed usunięciem.
- W **Karierze → Ćwiczenia** można sprawdzić cztery zadania po 100 XP. Przy naprawie trasy najpierw zarejestruj awarię, a po odtworzeniu trasy ponów ping. Laboratorium nie nalicza punktów.

## Dane i instalacja

Wersja testowa Windows x64 wymaga .NET Framework 4.8. Przed instalacją zamknij program i wyłącz maszyny. Kopia całego folderu `%LOCALAPPDATA%\CloudSimulator` obejmuje również maszyny i pliki nowej infrastruktury. Instalator w dotychczasowym katalogu zastępuje lokalną aplikację. Starsze wydania nie rozpoznają przypisań sieci i dysków zapisanych w podfolderze Infrastructure. Nie przenoś samodzielnie plików QCOW2 ani cloud.xml.
