# ClassroomGuard 1.2

**Yaratuvchi — Muhammadiev Jahongirxon**  
Windows 10/11 x64 · O‘qituvchi va o‘quvchi kompyuterlari bir mahalliy tarmoqda ishlaydi.

## Windows o‘rnatuvchisi

1. Avval ma’lumotlar va kalitning himoyalangan zaxirasini oling. O‘quvchi hisobidan chiqing va Admin dasturini yoping. Windows 10/11 x64 va Microsoft Edge WebView2 Runtime kerak. Paket raqamli imzosiz.
2. O‘qituvchi kompyuterida **ClassroomGuard-1.2-Setup.exe → O‘qituvchi** ni tanlang. Yangi xonada mahalliy tarmoq orqali qurilmalarni topish uchun UDP 8788 bandini belgilang. Windows tarmoq profili Private yoki Domain bo‘lsin. Ish stolidagi ClassroomGuard Admin yorlig‘ini odatdagi o‘qituvchi hisobidan oching.
3. **Sozlamalar** bo‘limida yangi sinf kaliti yarating yoki avvalgi kalitni yuklang. Uni o‘quvchilarga bermang.
4. O‘quvchi kompyuterida xuddi shu EXE orqali **O‘quvchi** ni tanlang. Administrator tasdiqlagach, oddiy mahalliy hisoblarni belgilang. Kalitni tanlang va birinchi o‘rnatishda tiklash parolini ikki marta kiriting. Yangilashda avvalgi hisoblar ham belgilanganini tekshiring.
5. Qurilma faylini saqlang. O‘qituvchi kompyuterida **Sozlamalar → Qurilma sertifikatini yuklash** orqali ushbu JSON faylni oching. Nusxa saqlanmagan bo‘lsa, administrator asl faylni o‘quvchi kompyuteridagi `%ProgramData%\ClassroomGuard\device-enrollment.json` manzilidan olishi mumkin. O‘quvchi Windows hisobiga qayta kiring. Dastlabki parolni almashtiring.
6. Ikkala kompyuterda bittadan namuna test va PDF bilan tekshiring. O‘qituvchi dasturini Windows ilovalar ro‘yxatidan olib tashlash mumkin. Baza va PDF fayllari saqlanadi. O‘quvchi dasturi uchun **Sozlamalar → Favqulodda olib tashlash** bo‘limidan foydalaning.

## Testni sinab ko‘rish

1. Ish stolidan ClassroomGuard Admin dasturini oching.
2. **Testlar bazasi → Namunani ochish** orqali uchta savolni ko‘ring. **Saqlash** tugmasini bosing. Bu bosqichni o‘quvchi kompyuterisiz ham sinab ko‘rish mumkin.
3. Avvalgi o‘rnatishda sinf kaliti va qurilma sertifikatlarini saqlang. Birinchi o‘rnatish uchun quyidagi tartibdan foydalaning.
4. **Sinf** sahifasida o‘quvchi kompyuterlarini belgilang. **Test biriktirish → Biriktirish** tugmasini tanlang. Qurilmalar ro‘yxatini tekshirib, yuborishni tasdiqlang. Kartada sinxronlangan testlar soni ko‘rinadi.
5. O‘quvchi **Testlar** bo‘limida ism-familiyasini yozadi, testni tanlaydi va boshlaydi. Javoblar Agent xizmatida saqlanadi. Vaqt tugaganda oxirgi saqlangan javoblar baholanadi.
6. O‘qituvchida **Natijalar → PDF** hisobotni ochadi. **PDF papkasi** barcha hisobotlarni ko‘rsatadi. Ism, sinf, kompyuter, test yoki sana bo‘yicha qidiring. Ro‘yxatdagi o‘rtacha natija filtrga mos hisoblanadi.

## Manba paketini skript bilan o‘rnatish

O‘qituvchi va o‘quvchi dasturlarini birga yangilang. Tayyor Windows to‘plamida .NET muhiti bor. Manba arxivini ishlatsangiz, oldin Windows’da .NET 8 SDK bilan `scripts\build.ps1` ni bajaring. Paket imzolanmagan. Avval ikkita sinov kompyuterida tekshiring.

- **O‘qituvchi** — Sozlamalarda yangi kalit yarating va uni faqat administrator o‘qiy oladigan joyda saqlang. Avvalgi sinf uchun mavjud kalitni yuklang. Administrator PowerShell oynasida to‘plamning asosiy papkasidan `.\scripts\install-admin-firewall.ps1` ni bajaring. Tarmoq Private yoki Domain bo‘lishi kerak.
- **O‘quvchi** — standart mahalliy Windows hisobidan foydalaning. `Agent`, `StudentShell` va `Ctl` papkalari `artifacts` ichida tursin. O‘quvchiga o‘qituvchi kaliti, test javoblari, Admin konfiguratsiyasi yoki namuna javob fayllarini bermang. Administrator PowerShell oynasida quyidagi misoldagi kalit yo‘li va hisob nomini almashtiring.

```powershell
.\scripts\install.ps1 -ClassroomKeyFile C:\AdminOnly\classroom.key -StudentUsers student
```

Yangi o‘rnatishda 12–256 belgili favqulodda tiklash paroli ikki marta so‘raladi. Uni xavfsiz joyga yozib qo‘ying. Mavjud o‘rnatish paroli saqlanadi. Eski umumiy parol ishlatilgan bo‘lsa, **Sozlamalar → Favqulodda parolni o‘zgartirish** orqali almashtiring. Dastlabki o‘qituvchi hisobiga kirish va parolni almashtirish tartibi DEPLOY.md faylining 4-bo‘limida berilgan.

- **Bog‘lash** — o‘quvchi kompyuteridagi `%ProgramData%\ClassroomGuard\device-enrollment.json` faylini administrator orqali o‘qituvchiga olib o‘ting. **Sozlamalar → Qurilma sertifikatini yuklash** orqali ID va sertifikatni tekshiring. StudentShell ishga tushishi uchun o‘quvchi hisobiga qayta kiring. Sinf sahifasida qurilma tayyor bo‘lishini kuting.
- **Yangilash** — o‘quvchi hisobidan chiqing. Avval mavjud ma’lumotlar va sozlamalarning himoyalangan zaxirasini oling. Eski sinf kalitidan foydalaning. Dastlabki o‘rnatishdagi kabi Agent, StudentShell va Ctl to‘plamini yangilang. Admin dasturini ham yangi papkadan ishga tushiring.

## Test yaratish va savol yuklash

- **Yangi test** orqali nom, fan, sinf va vaqtni kiriting. 0 daqiqa cheklanmagan vaqtni bildiradi. Har bir savolda 2–8 ta turli variant bo‘lsin. To‘g‘ri javobni doira bilan belgilang. Bir testga 1–200 ta savol qo‘shiladi.
- **Fayl yuklash** bazaga yangi test qo‘shadi. **Savollar yuklash** joriy muharrirga qo‘shadi. UTF-8 CSV, TSV va JSON qabul qilinadi. CSV sarlavhalari `Savol,A,B,C,D,Javob,Mavzu,Izoh`. Javob ustunida A–H harflari yoziladi. JSON uchun CorrectIndex noldan boshlanadi. Misollar `examples` ichida. Bir yuborishda barcha qoidalar bilan birga 512 KiB va 1 000 ta savol chegarasi amal qiladi.
- **Bitta urinish** o‘sha PC, Windows hisobi va test ID si bo‘yicha tekshiriladi. Ism o‘zgartirish yangi urinish bermaydi. Qayta topshirish uchun test nusxasini yangi ID bilan biriktiring. Ism o‘quvchi tomonidan yoziladi, shaxsni avtomatik tasdiqlamaydi.
- **Biriktirish** mavjud qoidalar va boshqa testlarni saqlaydi. To‘liq **Qoidalar → Barchaga yuborish** buyrug‘i alohida ro‘yxatlarni almashtiradi. Faol dars tugashi yoki uzilgan PC qaytishi kutiladi. Boshlangan urinish eski savollari bilan davom etadi.
- Qoralama shu o‘qituvchi profilida saqlanadi. **Saqlash** tasdiqlangandan keyin test SQLite bazasiga o‘tadi. Bazadagi testni o‘chirish oldingi natijalarni yoki PC ga biriktirilgan nusxani o‘chirmaydi.

## Hisobotni topish va tiklash

Admin ochiq turganida taxminan har 4 soniyada tarmoqdagi qurilmalar tekshiriladi. Agent har urinishni navbatda saqlaydi. Admin natijani olib mahalliy bazaga yozadi, PDF yaratadi va shundan keyin qabulni tasdiqlaydi. Agar aloqa uzilsa, Admin va o‘quvchi PC yana bir tarmoqqa qaytganda qayta urinadi. Telegram ixtiyoriy. Hisobotlar uchun internet talab qilinmaydi.

- Baza — `%LOCALAPPDATA%\ClassroomGuard\classroom.db`
- PDF — `%LOCALAPPDATA%\ClassroomGuard\result\YYYY-MM-DD_HHmmss_<urinish-ID>.pdf`
- Agentdagi urinishlar — `%ProgramData%\ClassroomGuard\attempts.json`

PDF nomi o‘qituvchi kompyuteri mahalliy vaqtiga mos. Eski arxivda yakun vaqti yo‘q bo‘lsa, boshlanish sanasi ishlatiladi. PDF yo‘qolsa, **Natijalar → PDF** uni bazadan tiklaydi. Hisobot ichida to‘g‘ri javoblar ham bor. O‘qituvchi Windows profilidan boshqa foydalanuvchilarga ruxsat bermang. Admin yopiq paytda baza va result papkasining zaxirasini birga oling.

PDF almashinuvi faqat Agent orqali biriktirilgan testlar uchun ishlaydi. To‘garakdagi mustaqil mashqlar va brauzer muharriri alohida ishlaydi. Bir sinfda bitta asosiy Admin kompyuteridan foydalaning. Birinchi tasdiqlagan Admin natijani qabul qiladi.

## Ishga tushirishdan oldin

Ikki PC da namuna testini topshiring. Keyin Admin yopiq holatda ikkinchi urinishni yakunlang. Adminni qayta ochib, har ikkala PDF alohida kelishini, ball, ism, vaqt va javoblarni tekshiring. Ekran masshtabi, tungi rejim, xizmat qayta ishga tushishi va favqulodda tiklashni ham sinang.
