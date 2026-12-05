#  Generic Application

**Generic Application: Modern & Scalable Boilerplate**
.NET 10 ekosistemi üzerinde inşa edilmiş; esneklik, ölçeklenebilirlik ve yüksek yeniden kullanılabilirlik hedeflenerek tasarlanmış kapsamlı bir API altyapısıdır. Bu proje, bir yazılımın üretim ortamına (production-ready) çıkması için gereken tüm temel ihtiyaçları, SOLID prensiplerinden ödün vermeden tek bir çatı altında toplar.

**Proje Amacı**  
Modern yazılım dünyasında "tekerleği her seferinde yeniden icat etmemek" kritik bir önem taşır. Bu projenin temel amacı; her ölçekteki iş için, güvenliği ve performansı odağına alan, mikroservis dönüşümüne hazır bir başlangıç noktası sağlamaktır.

---

##  Başlıca Özellikler

- Katmanlı mimari
- CQRS ve MediatR ile komut ve sorguların ayrıştırılması  
- JWT Authentication + Refresh Token sistemi  
- Modüller arası gevşek bağ 
- Test altyapısı (Unit)
- Localization altyapısı
- Rate limiting
- Idempotency koruması
- CSRF ve XSS gibi security altyapıları
- Policy bazlı yetkilendirme
- UoW altyapısı
- Log altyapısı
- Cache altyapısı
- Queue altyapısı
- Retry And DeadLetter altyapısı
- **Geliştirmeye Açık Mimari:**  
  - İlerleyen zamanlarda mikroservis mimarisine evrilebilir.  
  - Yeni özellikler kolayca entegre edilebilir.  
  - Alternatif veri kaynakları (SQL, NoSQL) ile hibrit çözümler uygulanabilir 
- Tam Observability (Gözlemlenebilirlik): OpenTelemetry standartlarında Logs, Traces ve Metrics takibi.
- Merkezi İzleme: otel-collector desteği ile verilerin merkezi olarak işlenmesi ve istenilen backend'e (Jaeger, Prometheus, Grafana vb.) aktarılması.


---

## Mimari ve Teknik Kabiliyetler
Proje, karmaşıklığı yönetmek ve sürdürülebilirliği artırmak için modern mimari desenleri bir araya getirir:

**Çekirdek Mimari**
- Clean Architecture & Layered Approach: Bağımlılıkların merkeze (domain) aktığı, teknoloji bağımsız katmanlı yapı.
- CQRS & MediatR: Komut (Command) ve sorguların (Query) birbirinden ayrıştırılmasıyla sağlanan yüksek okunabilirlik ve performans.
- Unit of Work (UoW) & Repository Pattern: Veri tutarlılığı ve merkezi veri erişim yönetimi.

**Güvenlik ve Dayanıklılık**
- Gelişmiş Kimlik Doğrulama: JWT (JSON Web Token) ve Refresh Token mekanizması ile kesintisiz ve güvenli oturum yönetimi.
- Güvenlik Katmanları: CSRF ve XSS saldırılarına karşı yerleşik koruma; Policy-based yetkilendirme ile granüler erişim kontrolü.
- Resilience (Dayanıklılık): Hata anında otomatik Retry mekanizmaları ve işlenemeyen mesajlar için Dead Letter Queue yönetimi.
- Idempotency & Rate Limiting: Tekrarlanan isteklerin yan etkilerini önleme ve API limitlendirme ile kaynak koruması.

**Altyapı Servisleri**
- Caching & Queue: Performans için merkezi önbellekleme ve asenkron süreç yönetimi için mesaj kuyruğu entegrasyonu.
- Gözlemlenebilirlik (Logging): Uygulama içi tüm olayların izlenebilirliğini sağlayan yapılandırılmış log altyapısı.
- Localization: Çok dilli uygulama desteği için esnek yerelleştirme sistemi.

**Modern Gözlemlenebilirlik (Observability)**
- OpenTelemetry & OTel Collector: Uygulama, vendor-agnostic (satıcı bağımsız) bir izleme altyapısına sahiptir. OpenTelemetry SDK'ları kullanılarak üretilen tüm telemetri verileri (Logs, Traces, Metrics), doğrudan bir OTel Collector katmanına aktarılır.
- Dağıtık İzleme (Distributed Tracing): İsteklerin (Request) servisler arasındaki yolculuğu uçtan uca izlenebilir; darboğazlar ve hata noktaları noktasal olarak tespit edilebilir.
- Metrikler ve Performans: Sistem kaynak kullanımı ve uygulama özelindeki (business metrics) veriler gerçek zamanlı olarak takip edilebilir.
- Structured Logging: Uygulama içi olaylar, sadece metin olarak değil, analiz edilebilir ve sorgulanabilir "yapılandırılmış veri" formatında işlenir.

---

##  Teknoloji Stack

| Katman/Alan            | Teknolojiler / Araçlar             |
|------------------------|------------------------------------|
| Framework              | .NET 10 (ve sonrası)                |
| Mimari Yapı            | Clean Architecture / CQRS           |
| ORM                    | Entity Framework Core              |
| Security               | JWT, Refresh Token, Policy-based Auth    |
| Mimari                 | Clean Architecture |
| Logging                | Serilog |
| Validasyon             | FluentValidation                   |
| Dokümantasyon          | Swagger                     |

| Mesajlaşma             | MassTransit + RabbitMQ (EF Core transactional outbox) |
| Cache / Rate limit     | Redis |
| Test                   | xUnit, Testcontainers (SQL Server, Redis, RabbitMQ) |

---

## Çalıştırma

### Docker Compose (önerilen)

```bash
cp .env.example .env        # isteğe bağlı: şifreleri/secret'ları değiştirin
docker compose up -d --build
```

- API: http://localhost:8080 (Swagger: `/swagger`)
- Sağlık: `GET /health/live` (süreç ayakta mı), `GET /health/ready` (SQL Server, Redis, RabbitMQ)
- İlk açılışta migration'lar uygulanır ve `.env`'deki `SEED_ADMIN_EMAIL` / `SEED_ADMIN_PASSWORD` ile bir admin kullanıcı oluşturulur.
- Gözlemlenebilirlik araçları (OTel Collector, Elasticsearch, Kibana, Prometheus, Grafana) isteğe bağlıdır:
  `docker compose --profile observability up -d --build`

### Yerel (IDE / `dotnet run`)

`ASPNETCORE_ENVIRONMENT=Development` ile `appsettings.Development.json` kullanılır (LocalDB, `localhost` Redis/RabbitMQ, yalnızca yerel secret'lar). Admin kullanıcı için:

```bash
dotnet user-secrets set "Seed:AdminEmail" "admin@local.test" --project WebAPI
dotnet user-secrets set "Seed:AdminPassword" "<en az 8 karakter>" --project WebAPI
```

### Yapılandırma

`appsettings.json` ortamdan bağımsız ayarları içerir; altyapı adresleri ve secret'lar bilerek boştur. Development dışındaki ortamlarda şu değerler ortam değişkeniyle verilmelidir, aksi halde uygulama açılışta anlaşılır bir hatayla durur:

| Ayar | Ortam değişkeni |
|------|-----------------|
| SQL Server | `ConnectionStrings__SqlServerConnectionString` |
| Redis | `Cache__RedisConfiguration` |
| RabbitMQ | `Queue__RabbitMqHost`, `Queue__RabbitMqPort`, `Queue__RabbitMqUsername`, `Queue__RabbitMqPassword` |
| JWT / CSRF (≥ 32 byte) | `Jwt__SecretKey`, `Csrf__SecretKey` |
| Tarayıcı istemcisi origin'leri | `WebClient__TrustedOrigins__0`, `__1`, ... |
| Proxy arkasında çalışma | `ForwardedHeaders__KnownProxies__0`, `ForwardedHeaders__KnownNetworks__0` |

### Testler

```bash
dotnet test UnitTest          # birim testleri (Docker gerekmez)
dotnet test IntegrationTest   # uçtan uca testler; Docker çalışıyor olmalı (Testcontainers)
```

Entegrasyon testleri uygulamayı gerçek SQL Server, Redis ve RabbitMQ container'larıyla başlatır; migration zinciri, login/refresh token rotasyonu, CSRF, rate limit ve outbox → RabbitMQ → cache invalidation akışı doğrulanır.

### CI

`.github/workflows/ci.yml` her push/PR'da derleme (uyarılar hata sayılır), birim testleri, entegrasyon testleri ve Docker imajı derlemesini çalıştırır.
