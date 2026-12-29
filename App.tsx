import React, { useEffect, useState } from "react";
import { invoke, isTauri } from "@tauri-apps/api/core";
import {
  LayoutDashboard,
  Server,
  Network,
  HardDrive,
  Settings,
  Play,
  RefreshCw,
  Cpu,
  MemoryStick,
} from "lucide-react";
type Host = {
  arch: string;
  cpu: number;
  ram: number;
  free: number | null;
  kvm: boolean;
  ready: boolean;
};
const pages = ["Przegląd", "Compute", "Networking", "Storage", "Ustawienia"];
const icons = [LayoutDashboard, Server, Network, HardDrive, Settings];
const size = (n?: number | null) =>
  n == null ? "—" : (n / 2 ** 30).toFixed(1) + " GiB";
export default function App() {
  const [tab, go] = useState(0),
    [host, setHost] = useState<Host>(),
    [name, setName] = useState("Moje laboratorium"),
    [draft, edit] = useState(""),
    [busy, setBusy] = useState(false),
    [msg, report] = useState("");
  const refresh = async () => {
    if (!isTauri()) return;
    try {
      setHost(await invoke<Host>("host"));
    } catch (e) {
      report(String(e));
    }
  };
  useEffect(() => {
    void refresh();
    if (isTauri())
      invoke<string>("settings", { name: null })
        .then((n) => {
          edit(n);
          setName(n);
        })
        .catch((e) => report(String(e)));
  }, []);
  async function start() {
    setBusy(true);
    report("Uruchamianie systemu Linux…");
    try {
      report(
        (await invoke<string>("boot")) +
          " · Test zakończony. Maszyna wyłączona.",
      );
    } catch (e) {
      report("Błąd startu VM · " + String(e));
    } finally {
      setBusy(false);
    }
  }
  return (
    <>
      <aside>
        <h3>
          <img src="/logo.svg" />
          Cloud Simulator
        </h3>
        <nav>
          {pages.map((p, i) => {
            const Icon = icons[i];
            return (
              <button key={p} aria-pressed={tab === i} onClick={() => go(i)}>
                <Icon size={18} />
                {p}
              </button>
            );
          })}
        </nav>
        <small>Wersja 0.0.1</small>
      </aside>
      <main>
        <header>
          <span>Laboratorium lokalne　/　{name}</span>
          <button onClick={refresh} disabled={!isTauri()}>
            <RefreshCw size={15} />
            Odśwież
          </button>
        </header>
        <h1>{pages[tab]}</h1>
        {!isTauri() && (
          <p>
            Podgląd w przeglądarce. Odczyt sprzętu i start VM wymagają aplikacji
            desktopowej.
          </p>
        )}
        {tab === 0 && (
          <section>
            <article>
              <Cpu />
              Procesory logiczne<strong>{host?.cpu ?? "—"}</strong>
              {host?.arch}
            </article>
            <article>
              <MemoryStick />
              Pamięć RAM<strong>{size(host?.ram)}</strong>Łącznie
            </article>
            <article>
              <HardDrive />
              Miejsce na dysku<strong>{size(host?.free)}</strong>Wolne
            </article>
          </section>
        )}
        {tab < 2 && (
          <>
            <div className="hero">
              <small>QEMU　/　TCG</small>
              <h2>Test uruchomienia Linuxa</h2>
              <p>1 vCPU · 256 MiB RAM · Bez sieci</p>
              <p>Po starcie gość wypisze wersję jądra i sam się wyłączy.</p>
              <button disabled={busy || !host?.ready} onClick={start}>
                <Play size={16} />
                {busy ? "Trwa test…" : "Uruchom maszynę"}
              </button>
            </div>
            <p>
              Obraz QEMU　
              <b>
                {!host
                  ? "—"
                  : host.ready
                    ? "Dostępny"
                    : "Brak obrazu lub Podmana"}
              </b>
              　 · 　Dostęp do KVM　
              <b>{!host ? "—" : host.kvm ? "Tak" : "Nie"}</b>
            </p>
          </>
        )}
        {tab === 2 && (
          <article>
            Sieci VCN i reguły ruchu pojawią się po wdrożeniu zarządzania
            maszynami.
          </article>
        )}
        {tab === 3 && (
          <article>
            Testowa VM działa w pamięci. Trwałe dyski są w planie.
          </article>
        )}
        {tab === 4 && (
          <form
            onSubmit={async (e) => {
              e.preventDefault();
              try {
                const n = await invoke<string>("settings", { name: draft });
                setName(n);
                edit(n);
                report("Zapisano ustawienia");
              } catch (e) {
                report(String(e));
              }
            }}
          >
            <label>
              Nazwa laboratorium
              <input
                required
                maxLength={48}
                value={draft}
                onChange={(e) => edit(e.target.value)}
              />
            </label>
            <button disabled={!isTauri() || !draft.trim()}>Zapisz</button>
          </form>
        )}
        <output aria-live="polite">{msg}</output>
      </main>
    </>
  );
}
