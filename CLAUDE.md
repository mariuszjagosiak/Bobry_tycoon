# Zasady pracy w tym projekcie

- `Tools/Tests`, `Captures` i `ArtSource` NIGDY nie są sprzątane ani usuwane (także przy porządkach po zadaniu).
- Po każdym kroku uruchom wszystkie testy z `Tools/Tests` i podaj łączną liczbę sprawdzeń oraz wynik kompilacji
  (w tym Android i iOS):
  `powershell -ExecutionPolicy Bypass -File Tools\Tests\run.ps1` (opis: `Tools/Tests/README.md`).
- Commit (lokalny) tylko na wyraźne polecenie „zrób commit”. Nigdy push: push robi właściciel.
- `Main.unity` nie edytujemy ręcznie.
- Wszystkie teksty w grze są po angielsku.
- Odpowiedź w jednym bloku do skopiowania, z „Czas rozpoczęcia”, „Czas zakończenia” i „Czas pracy”
  (z zegara komputera, z sekundami).

- Testy manualne = scenariusze w `Tools/Scenarios` uruchamiane z panelu Dev; po każdym kroku dopisz lub zaktualizuj
  scenariusz dla zmienionej funkcji i zaktualizuj scenariusze regresji (S00_reset_check pilnuje czystego resetu).

# Przed premierą

- Zastąpić `FakeRewardedAds` prawdziwymi reklamami (AdMob).
- Usunąć przyjmowanie zapisów sprzed wersji 10 bez sumy kontrolnej.
- Zmienić nazwę firmy i bundle ID (teraz `DefaultCompany`).
- Ująć serwery czasu (Google, Cloudflare, Microsoft) w polityce prywatności.
- Zweryfikować czytelność najmniejszej czcionki na małych telefonach Android.
