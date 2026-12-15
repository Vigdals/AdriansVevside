# AdriansVevside

[Opne dashbordet](https://vigdalpi.duckdns.org/) · [Langrenn](https://vigdalpi.duckdns.org/Langrenn) · [Norske dataangrep](https://vigdalpi.duckdns.org/it-sec/dataangrep) · [Drift på Raspberry Pi](#drift-på-raspberry-pi)

Personleg, offentleg dashbord for Sogndal med vêr, skiløyper, fotball, nyheiter og driftsstatus. Bygd med **ASP.NET Core MVC på .NET 10**, Razor, Bootstrap og JavaScript. Nginx tek imot HTTPS og sender trafikken vidare til webappen i Docker på ein Raspberry Pi 4.

**Ingen innlogging og ingen database.** MariaDB, brukarkontoar og tilhøyrande oppsett er fjerna. Du treng verken tilkoplingsstreng, migreringar eller ein administratorbrukar. API-nøklar til eksterne tenester er noko anna enn innlogging på nettsida.

## Kom i gang

Køyr frå prosjektsrota med Git og .NET 10 SDK. Docker, Pi og API-nøklar er ikkje nødvendige for å starte appen.

```sh
git clone https://github.com/Vigdals/AdriansVevside.git
cd AdriansVevside
dotnet restore Adrians.sln
dotnet build Adrians.sln -c Debug --no-restore
dotnet run --project Adrians/Adrians.csproj --launch-profile Adrians
```

Opne [localhost:7289](https://localhost:7289) med utviklarsertifikat, eller sjå adressene i terminalen. Profilen lyttar også på HTTP-port 5063. Bruk `dotnet watch --project Adrians/Adrians.csproj` ved utvikling.

**Manglande kort lokalt?** Snødjupn og Barça treng nøklar. Pi-status og to av løypeområda brukar filer frå verten. «Preppestatus ukjend» for Hodlekve og Brunestegen på ein utviklings-PC er normalt utan desse filene.

## Sider og datakjelder

| Rute | Innhald | Kjelde og oppdatering |
| --- | --- | --- |
| `/` | Klokke, vêr, renovasjon, neste kamp for Sogndal og Barcelona, løyper, nedteljingar og driftsstatus | MET, SIMAS/Norkart, NIFS, løypetenestene, Uptime Kuma og lokal status. Dashbordet friskar opp innhald kvart femte minutt. |
| `/Home/Pi` | Forenkla infoskjerm med klokke, vêr og tømmekalender | Lastar sida på nytt kvart femte minutt. |
| `/Langrenn` | Preparering, snødjupn og vêr | Sporet, Løyper.net, MET Frost og korttidsvarsel. |
| `/Langrenn/Heggis`, `/Langrenn/Hodlekve`, `/Langrenn/Brunestegen` | Områdesider med løypekart, webkamera og vêr | Heggis er Heggmyrane. Langrennskameraet der blir oppdatert kvart minutt. |
| `/it-sec` | Prioriterte tryggleiksnyheiter, søk og filter | RSS/Atom. Gamle lenkjer til `/digi` og `/digi/index` blir vidaresende. |
| `/it-sec/dataangrep` | Norske dataangrep med nøkkeltal, månadsgraf og hendingslogg | FM CyberSecurity, sjå nedanfor. |
| `/WowNews` | WoW Forever, vekesamandrag, filter og ressursar | Wowhead Classic Series og The Forever Era (Blue Posts). 60 sekund mellom oppfriskingar. Ved feil kan siste vellukka innhenting vere lagra i inntil 24 timar. |
| `/HackerNews` | Artiklar frå Hacker News | Hacker News API, 15 minutt i minnet. |
| `/Fpl` | Fristar i Fantasy Premier League | FPL API, éin time i minnet. |
| `/Barca` | Komande Barcelona-kampar | football-data.org. Dashbordet nyttar NIFS i staden. |
| `/healthz` | Svarar med `ok` når webappen svarar | Sjekkar ikkje eksterne kjelder, cron eller datakvalitet. |

[Morgonguiden](https://morningsguide.duckdns.org/) og [WoW Forever Countdown](https://wowforevercountdown.duckdns.org/) er eigne appar med separate bygg og utrullingar, ikkje MVC-ruter i dette prosjektet.

### IT-sec og hendingsloggen

`SecurityNewsService` hentar og slår saman nyheiter frå:

- **NSM**: sårbarheitsvarsel
- **CISA**: sikkerheitsvarsel
- **BleepingComputer**: sikkerheitsnyheiter
- **Microsoft MSRC**: Microsoft-sikkerheitsnyheiter
- **Krebs on Security**: sikkerheitsanalysar
- **GitHub Security**: sikkerheit i utvikling og leveransekjeder
- **.NET Blog**: .NET og programvareutvikling

Artiklane blir sorterte etter publiseringstidspunkt (nyaste først) og avgrensa til 180 samla treff. Sida støttar søk og filtrering i nettlesaren utan nye serverkall. Kvar feed blir henta uavhengig, med om lag åtte sekund timeout og maksimum 35 artiklar per kjelde. Sida hentar ferske data ved kvar lasting og viser kva kjelder som ikkje svarar. Kjelder kan endre feed-adresser eller blokkere automatisk innhenting.

Kjeldene ligg i `Adrians/Services/SecurityNewsService.cs`. `SecurityNewsDigestService` vel inntil fem daterte saker frå siste veka, med vekt på utnytting, alvorlege sårbarheiter, offisielle varsel og utviklingsplattformer. Utvalet byggjer på ord i tittel og utdrag, ikkje ei verifisert risikovurdering.

[Norske dataangrep](Adrians/Services/NorwegianIncidentService.cs) les [CSV-en](https://fmcybersecurity.com/data/attacks/c-no-nb.csv) direkte frå **[FM CyberSecurity, Dataangrep i Norge](https://fmcybersecurity.com/innsikt/dataangrep/norge/)** ([CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)). Appen vel norske rader, fjernar duplikat etter ID og grupperer data for vising. Dette er offentleg kjende hendingar, ikkje ei fullstendig teljing av alle angrep.

- Søk, sektor og angrepstype påverkar både tala, grafen og loggen. Dei siste 12 månadene er eit rullerande tidsrom. Grafen viser 12 kalendermånader med inneverande månad til og med i dag.
- Første førespurnad etter 15 minutt hentar nye data. Samtidige lesarar deler éi henting. Ingen lokal CSV, database eller cron-jobb. «Henta» er tidspunktet for nedlasting, ikkje siste hending.
- Ved feil viser appen ikkje gamle tal. Nytt forsøk er mogleg etter eitt minutt. Ei synleg side utan påbegynt filterendring lastar seg automatisk på nytt.

## Konfigurasjon

Bruk User Secrets i utvikling. Byt ut plasshaldarane lokalt. Unngå å lagre reelle verdiar i delt terminalhistorikk.

```powershell
cd Adrians
dotnet user-secrets set "Frost:ClientId" "<klient-id>"
dotnet user-secrets set "Frost:ClientSecret" "<klienthemmelegheit>"
dotnet user-secrets set "FootballData:ApiKey" "<api-nøkkel>"
cd ..
```

| ASP.NET Core | Compose eller standardverdi | Bruk |
| --- | --- | --- |
| `Frost:ClientId`, `Frost:ClientSecret` | `FROST_CLIENT_ID`, `FROST_CLIENT_SECRET` i `.env` | Begge trengst for snømålingar. Frost-resultat blir lagra i 30 minutt. |
| `FootballData:ApiKey` | `FOOTBALLDATA_API_KEY` i `.env` | API-nøkkel for Barça. `FootballData:ApiUrl` styrer adressa. |
| `UptimeKuma:Enabled`, `BaseUrl`, `StatusPageSlug`, `CacheSeconds` | Compose: på, `http://uptime-kuma:3001/`, `vigdalpi`, 60 sekund | Offentleg status og hjarteslag. Kuma er ein eigen container. |
| `Sporet:StatusPath` | `/app/sporet/status.json` | Hodlekve |
| `Sporet:BrunestegenStatusPath` | `/app/sporet/brunestegen.json` | Brunestegen |

[.env.example](.env.example) er ein mal. Compose les `.env` og miljøvariablar. [docker-compose.yml](docker-compose.yml) omset nøklane til ASP.NET Core-format med dobbel understrek. `SPORET_STATUS_DIR` vel **vertsmappa** som blir montert i containeren, ikkje stien i .NET. Endringar i `.env` krev at Compose opprettar webcontaineren på nytt, ikkje berre ein omstart.

## Langrenn og e-postvarsel

[SporetStatusViewComponent](Adrians/ViewComponents/SporetStatusViewComponent.cs) deler status mellom dashbord, områdesider og Langrenn-menyen under same sidevising. Tidspunkt blir viste i norsk tid. «Sist preppa» er nyaste registrering, ikkje ein garanti for at heile løypa er ferdig.

| Område | Produsent | Når og kva |
| --- | --- | --- |
| Hodlekve | `sporet-varsel` på Pi-en | Minutt 00, 05, 10 osv. Lysløypa Sogndal (10058) og Sogndal øvre løype (10059). Menyen viser nyaste av dei to. |
| Brunestegen | `sporet-brunestegen` på Pi-en | Minutt 02, 07, 12 osv. Rute 10756. |
| Heggmyrane | [HeggmyraneService](Adrians/Services/HeggmyraneService.cs) i webappen | Ved oppstart og kvart femte minutt frå [Sogn Skisenter på Løyper.net](https://www.loyper.net/location/sognskisenter). Les områdetid frå data i HTML. Endringar i sideformatet kan bryte uttrekket. |

Dei to lokale Python-jobbane står for e-postvarslinga, også når nettsida ikkje er i bruk. Dei ligg utanfor Git og brukar eiga godkjenning mot Sporet og eigen SMTP-konfigurasjon. Heggmyrane-tenesta viser berre status. Ikkje monter konfigurasjonsmappa med token og SMTP-passord i webappen.

**Skil mellom sist sjekka og sist preppa.** Webappen les JSON-objektet `segment`, med nøkkel `rute-ID/segment-ID` og Unix-tid i sekund. Manglande eller uleseleg fil, meir enn 15 minutt sidan fila vart skriven eller `avvist: true` gir ukjend status. Ei løype som ikkje er preppa på fleire månader, kan likevel ha fersk status.

### Test med lokale eksempeldata

Køyr i PowerShell frå repo-rota. Filer og miljøvariablar gjeld berre lokal testing. Køyr blokka på nytt når filene blir for gamle.

```powershell
$dir = New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString()))
$env:Sporet__StatusPath = Join-Path $dir.FullName 'status.json'
$env:Sporet__BrunestegenStatusPath = Join-Path $dir.FullName 'brunestegen.json'
$t = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
@{segment=@{'10058/1'=$t; '10059/2'=($t-3600)}} | ConvertTo-Json | Set-Content $env:Sporet__StatusPath -Encoding ascii
@{segment=@{'10756/1'=($t-7200)}} | ConvertTo-Json | Set-Content $env:Sporet__BrunestegenStatusPath -Encoding ascii
dotnet run --project Adrians/Adrians.csproj
```

## Drift på Raspberry Pi

Driftsoppsettet er basert på Raspberry Pi 4, Debian 12 (Bookworm) på ARM64, Docker Engine med Compose og .NET 10 SDK på verten. Dette er ikkje ei komplett oppskrift for ein blank Pi. Vertsskript, cron, DNS, TLS, Docker-nettverk og innhaldet i eksisterande volum blir ikkje installerte av Git.

```text
DuckDNS → Nginx (80/443, TLS) → web (Kestrel, HTTP 8080)
                                  ├─ eksterne API, RSS og CSV
                                  ├─ Uptime Kuma på delt Docker-nettverk
                                  ├─ /app/wwwroot/status/deploy.json  ← deploy på verten
                                  └─ /app/sporet/*.json               ← cron på verten
```

Compose definerer berre `web` (container `adriansvevside`) og `nginx`. Port 8080 er intern. Begge har `restart: unless-stopped`. Nginx ventar på frisk webcontainer ved oppstart av heile oppsettet.

| Lagring | Føremål |
| --- | --- |
| `./Adrians/wwwroot/status` → `/app/wwwroot/status:ro` | [PublicPiStatusService](Adrians/Services/PublicPiStatusService.cs) les valfri `deploy.json`. Alt under webrota kan bli offentleg. Bruk berre publiserbare felt frå [PublicPiStatus](Adrians/Models/PublicPiStatus.cs), aldri rå loggar. |
| `SPORET_STATUS_DIR` → `/app/sporet:ro` | Standard på verten er `/home/pi/.local/state/sporet`. Heile mappa er montert, utanfor webrota. |
| `dataprotection_keys` | ASP.NET Core Data Protection. Dette er ikkje eit brukardatalager. |
| `nginx_conf`, `certbot_www`, `letsencrypt`, `nginx_cache` | Nginx-konfigurasjon, ACME-validering, sertifikat og cache. [nginx/app.conf](nginx/app.conf) er ikkje direkte montert. |

### Automatisk utrulling og vedlikehald

Pi-en sjekkar normalt `main` kvart femte minutt med `~/deploy-adriansvevside.sh`. Ein PR åleine endrar ikkje produksjon. GitHub Actions er ikkje sjølve utrullinga. Kontroller aktiv tidsplan med `crontab -l` og `/etc/cron.d/` på verten. Kommandohistorikk viser kva som er køyrt, ikkje om siste jobb var vellukka.

| Vertsskript utanfor repoet | Oppgåve |
| --- | --- |
| `~/deploy-adriansvevside.sh` | Oppdaterer utsjekka kode, byggjer og rullar ut webappen. Sjå `~/deploy-adriansvevside.log` og offentleg deploy-status. |
| `~/deploy-vigdals-morningsguide.sh`, `~/deploy-wowforever.sh` | Separate utrullingar. Unngå parallelle .NET-bygg på Pi-en. |
| `~/scripts/pi-maintenance.sh` | Lokalt vedlikehald. `check` er brukt for kontroll, `nginx` og `apps` for oppdateringar. Les gjeldande skript før køyring. Felles byggelås: `/tmp/pi-dotnet-build.lock` med `flock`. |
| `~/renew-vigdalpi-cert.sh` | Fornying av TLS-sertifikat. Kontroller utløpsdato og at Nginx har lasta nytt sertifikat. |
| `~/backup-adriansvevside.sh` | Lokal backup. Kontroller innhald og gjenoppretting etter at databasen vart fjerna. |
| `~/.local/bin/sporet-varsel`, `~/.local/bin/sporet-brunestegen` | Løypestatus og e-post, starta frå eigne filer i `/etc/cron.d/`. |

### Manuell bygging på ein konfigurert vert

[Dockerfile.pi](Dockerfile.pi) kopierer **ferdig publiserte filer**. Eit nytt Docker-bygg utan ny `dotnet publish` kan dermed køyre gammal kode. [Dockerfile](Dockerfile) er eit alternativ som byggjer frå kjeldekode i fleire steg. Compose brukar Pi-varianten.

Bruk normalt deploy-skriptet. Ved manuell testing: avklar først at ingen automatisk jobb køyrer eller vil overskrive testen. Kontroller grein og commit. Denne sekvensen oppdaterer berre webappen og føreset eksisterande nettverk og proxy.

```bash
cd ~/AdriansVevside
git status --short --branch
git log -1 --oneline
docker compose config -q &&
dotnet publish Adrians/Adrians.csproj -c Release -o publish /p:UseAppHost=false &&
docker compose up -d --build --no-deps --wait web
```

Ved første oppsett: kopier `.env.example` til `.env` berre om fila ikkje finst, avgrens lesetilgangen og fyll ut lokale verdiar. Nginx treng i tillegg gyldig konfigurasjon og sertifikat i voluma. Andre appar og Uptime Kuma må dele eit Docker-nettverk med tenesta som skal nå dei. Manuelle nettverkstilkoplingar kan forsvinne når containerar blir oppretta på nytt.

### Driftskontroll og feilsøking

Køyr frå repo-rota på Pi-en. Kontroller først webappen, så proxyen og til slutt dei eksterne datakjeldene.

```bash
docker compose ps
docker compose logs --tail 60 web nginx
docker compose exec -T web curl -fsS http://127.0.0.1:8080/healthz
docker compose exec -T nginx nginx -t
curl -fsS https://vigdalpi.duckdns.org/healthz
systemctl is-active cron
sudo journalctl -u cron --since "20 minutes ago" | grep -E 'sporet|deploy-adriansvevside'
docker compose exec -T web ls -l /app/sporet/status.json /app/sporet/brunestegen.json /app/wwwroot/status/deploy.json
```

| Symptom | Sjekk først |
| --- | --- |
| Ny commit, gammal side | Samanlikn `git rev-parse --short HEAD`, deploy-loggen og commit i `deploy.json`. Sjekk publisering og om byggelåsen var opptatt. |
| Intern helsesjekk OK, ekstern feilar | DNS, sertifikat, Nginx-logg, proxy-mål og delt nettverk etter ny container. `nginx -t` testar konfigurasjonen, ikkje at appen svarar. |
| Pi-status ukjend | Kontroller statusfila, lesetilgang og JSON-format. Kuma-status kjem separat via nettverket. |
| Hodlekve eller Brunestegen ukjend | Sjekk endringstid på JSON-filene og `cron.log` eller `brunestegen.log` i statusmappa. Ved 401 må tilgangen fornyast på verten. Cron-loggen viser oppstart, ikkje at API-kallet lukkast. |
| Heggmyrane ukjend | Sjå etter åtvaringar frå `HeggmyraneService` og kontroller om kjeldesida har endra format. |
| Manglande IT-sec-saker eller graf | Sjå kjeldestatus og loggar frå `SecurityNewsService` eller `NorwegianIncidentService`. Sjekk tilgjenge, tidsavbrot og feltformat. |

**Gjenoppretting:** Ta vare på sist kjende gode commit eller image, vertsskript, cron-oppsett, konfigurasjon og nødvendige volum i sikra backup. Test at dei kan gjenopprettast. Ved feil etter fletting: reverser endringa i Git og rull ut på nytt. Ei lokal tilbakerulling kan bli overskriven ved neste automatiske sjekk. Unngå `docker compose down -v` som feilsøking, då mellom anna Nginx-konfigurasjon og sertifikat ligg i volum.

## Kode og kvalitetssikring

- [Program.cs](Adrians/Program.cs): konfigurasjon, DI, HTTP-klientar, minnecache, bakgrunnsteneste og ruting.
- `Adrians/Controllers`, `Services` og `Resources`: MVC-handlingar, datainnhenting og API-klientar.
- `Models`, `ViewModels`, `ViewComponents` og `Views` under `Adrians/`: datatypar og Razor-visingar. `wwwroot/` inneheld offentleg CSS, JavaScript og statiske filer.
- [CodeQL](.github/workflows/codeql.yml) analyserer C#. [ZAP Baseline](.github/workflows/zap-baseline.yml) sjekkar den offentlege sida dagleg eller manuelt. Funn stoppar ikkje nødvendigvis køyringa. [Dependabot](.github/dependabot.yml) sjekkar NuGet, Docker og GitHub Actions kvar veke.

Lag ei eiga grein og ein PR. Køyr `dotnet build Adrians.sln -c Release` og test endra ruter på stor og liten skjerm, også utan eksterne data. Løysinga inneheld ikkje eit eige testprosjekt.

Hald nøklar, tilgangstoken, SMTP-oppsett, HAR-filer, kommandologgar og private backup-filer utanfor Git. Bruk `docker compose config -q` for validering utan å skrive ut miljøverdiar. Ikkje legg administratorgrensesnitt eller Docker-socket bak den offentlege nettsida.

## Lisens

Koden har [MIT-lisens](LICENSE). Eksterne data, bilete og nyheiter har eigne vilkår.
