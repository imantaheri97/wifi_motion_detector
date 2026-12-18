# آسترا | Wi-Fi Motion Detector

[دانلود نصب‌کنندهٔ ویندوز](https://github.com/imantaheri97/wifi_motion_detector/releases/latest/download/Astra-Setup-1.0.2.exe) · [همهٔ نسخه‌ها](https://github.com/imantaheri97/wifi_motion_detector/releases)

<div dir="rtl">

آسترا تغییرات قدرت سیگنال وای‌فای را به موج‌های نور تبدیل می‌کند. در حالت عادی ذرات آبی حرکت می‌کنند. وقتی تغییر از آستانه بگذرد، موج نارنجی می‌شود و زمان رویداد ثبت می‌شود.

</div>

![Astra — blue signal](gpu-blue.png)
![Astra — possible motion](gpu-fire.png)

<div dir="rtl">

## نصب و آزمایش

۱. در ویندوز ۱۰ یا ۱۱ فایل نصب را از لینک بالا بگیرید و مسیر نصب را انتخاب کنید. فایل امضای دیجیتال تجاری ندارد. برنامه به دات‌نت فریم‌ورک ۴٫۸ نیاز دارد.

۲. رایانه را با وای‌فای به مودم وصل کنید. برای تنظیم اولیه حدود ۸ ثانیه محیط را آرام نگه دارید.

۳. بین مودم و رایانه راه بروید و تغییر نمودار را با زمان رویداد مقایسه کنید. اگر در محیط آرام هم هشدار می‌گیرید، حساسیت را کاهش دهید. پس از جابه‌جایی دستگاه، «تنظیم دوبارهٔ محیط» را بزنید.

۴. برای تمام‌صفحه کلید F11 و برای خروج Esc را بزنید. «نمایش آزمایشی» از داده‌های ساختگی استفاده می‌کند. اگر نمایش گرافیکی روی دستگاه شما مشکل دارد، میانبر «حالت سازگار» را از منوی شروع باز کنید.

## محدودیت و حریم خصوصی

برنامه به‌صورت محلی قدرت سیگنال اتصال فعلی (RSSI) را از ویندوز می‌خواند. به دوربین، میکروفون یا حساب کاربری نیازی ندارد. نرخ به‌روزرسانی کارت شبکه و تداخل رادیویی می‌توانند باعث تأخیر، هشدار اشتباه یا از دست رفتن حرکت شوند. تعداد رویدادها تعداد افراد یا حرکات را مشخص نمی‌کند. این ابزار آزمایشی برای حفاظت از جان یا اموال مناسب نیست.

## حذف

برنامه را ببندید و فایل Uninstall.exe را در پوشهٔ نصب اجرا کنید یا از بخش برنامه‌های نصب‌شدهٔ ویندوز، Astra Wi-Fi Motion را حذف کنید. اگر پس از حذف، آیکن‌ها هنوز روی دسکتاپ دیده می‌شوند، روی دسکتاپ کلید F5 را بزنید.

</div>

## Build on Windows

Use PowerShell 7 on 64-bit Windows with .NET Framework 4.8. The application embeds both Vazirmatn fonts and all shader files. The installer build also uses Python 3.10+ and Windows Installer.

~~~powershell
.\build.ps1
.\Astra.exe --test
.\build-release.ps1
~~~

The installer is written to the **dist** directory. Run **Astra.exe --software** for the CPU renderer. The optional **--gpu-test** runs a short windowed and fullscreen benchmark and writes its results to the current directory.

**Font credits** — [Vazirmatn](https://github.com/rastikerdar/vazirmatn) by the Vazirmatn Project Authors, distributed under the [SIL Open Font License 1.1](OFL.txt). This license covers the font files only.
