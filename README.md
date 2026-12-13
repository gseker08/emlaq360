# EmlakCrm

Emlak danışmanları için mobil CRM'in arka ucu (ASP.NET Core 8 + EF Core + PostgreSQL).

## Projeler

| Proje | İçerik |
|---|---|
| `src/EmlakCrm.Domain` | Entity'ler ve enum'lar |
| `src/EmlakCrm.Application` | Eşleştirme puanlaması (`MatchScorer`) |
| `src/EmlakCrm.Infrastructure` | `AppDbContext`, migration'lar, `MatchService` |
| `src/EmlakCrm.Contracts` | API ile mobil uygulamanın paylaştığı istek/yanıt modelleri |
| `src/EmlakCrm.Api` | JWT auth ve REST uç noktaları |
| `src/EmlakCrm.Mobile` | .NET MAUI mobil uygulama (Android, iOS) — iskelet, ekranlar onay bekliyor |
| `tests/EmlakCrm.Tests` | Birim testleri ve SQLite üzerinde API testleri |

## Çalıştırma

PostgreSQL gerekir. Geliştirme bağlantısı `appsettings.Development.json` içindedir
(`localhost`, veritabanı `emlakcrm`, kullanıcı ve şifre `postgres`).

```bash
dotnet tool restore
dotnet ef database update -p src/EmlakCrm.Infrastructure -s src/EmlakCrm.Api
dotnet run --project src/EmlakCrm.Api
```

Swagger: http://localhost:5167/swagger

Canlı ortamda `ConnectionStrings__Default` ve en az 32 baytlık `Jwt__Key` ortam değişkeni olarak verilmelidir.

## Mobil uygulama

.NET 10 MAUI, Android ve iOS hedefli (iOS yalnızca macOS/Windows'ta derlenir). Shell + MVVM (CommunityToolkit.Mvvm),
JWT oturumu `SecureStorage`'da tutulur. API adresi giriş ekranından değiştirilebilir; varsayılan
Android emülatöründe `http://10.0.2.2:5167`, iOS simülatöründe `http://localhost:5167`.

```bash
dotnet workload install maui-android   # iOS için: maui-ios
dotnet build src/EmlakCrm.Mobile -f net10.0-android
```

## Test

```bash
dotnet test tests/EmlakCrm.Tests
```

(Çözümün tamamı mobil projeyi de içerdiği için kökte `dotnet test` MAUI iş yüklerini gerektirir.)

## Uç noktalar

- `POST /auth/register`, `POST /auth/login`
- `GET/POST /customers`, `GET/PUT/DELETE /customers/{id}`
- `PUT /customers/{id}/need`, `GET /customers/{id}/matches`
- `GET/POST /customers/{id}/notes`
- `POST /customers/{id}/followups`, `POST /customers/{id}/followups/{followUpId}/done`
- `GET/POST /properties`, `GET/PUT/DELETE /properties/{id}`, `GET /properties/{id}/matches`
- `GET/POST /properties/{id}/photos` (yükleme: multipart, alan adı `file`; JPEG, PNG veya WebP, en çok 10 MB, portföy başına 30)
- `GET/DELETE /properties/{id}/photos/{photoId}`, `PUT /properties/{id}/photos/order`
- `GET/POST /viewings` (`from`, `to`, `customerId`, `propertyId` filtreleri), `GET/PUT/DELETE /viewings/{id}`
- `PUT /viewings/{id}/outcome`
- `GET /today` (geciken takipler, bugünkü gösterimler, yeni eşleşmeler, biten yetkiler ve "kimi aramalı, neden" listesi)
- `GET /office`, `GET/POST /office/invitations`, `DELETE /office/invitations/{id}` (yönetici)
- `POST /office/assignments` müşteri atama/devretme, `GET /office/dashboard`, `GET /office/performance` (yönetici)

## Ofis ve roller

İlk kayıt olan kullanıcı yeni bir ofis kurar ve **Yönetici** olur. Yönetici `POST /office/invitations` ile bir e-posta için
davet kodu üretir; danışman `/auth/register` isteğinde aynı e-posta ve `inviteCode` ile kayıt olunca ofise **Danışman**
olarak katılır.

- Danışman yalnızca kendisine atanmış müşterileri (not, takip, gösterim, eşleşme) görür; yönetici ofisin tümünü görür.
- Portföyler ofiste herkese açıktır, ancak yalnızca ekleyen danışman ya da yönetici değiştirebilir.
- Atanmamış müşteriyi yalnızca yönetici görür ve atar.
- Satılık portföyün `canShare` değeri, EİDS onayı alınmış ve yetki süresi geçmemişse true olur (kiralıkta aranmaz).
- Eşleşme yanıtları puanın gerekçelerini (`reasons`) içerir.


Fotoğraflar `Storage:Root` klasörüne yazılır (varsayılan: API klasöründe `uploads/`).
