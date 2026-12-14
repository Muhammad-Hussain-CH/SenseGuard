# SenseGuard: viva preparation notes

Written by Abdullah Usman (09-131242-048)

## 1. The project
**What problem does SenseGuard solve, and for whom?**


**Walk through what happens when a fridge gets too warm, from sensor to phone.**


## 2. Architecture
**What is MQTT, and why use a broker instead of sending data directly to the app?**


**Why are there separate Core, Data, Service and Dashboard projects?**


## 3. The dashboard (MVVM)
**What are the Model, View and ViewModel? Give one example of each from SenseGuard.**


**How does a card turn red without any C# code that changes colors?**


**Why do we use Dispatcher.InvokeAsync when a reading arrives?**


**What is the difference between StaticResource and DynamicResource? Why does the theme switch need DynamicResource?**


## 4. Alerts
**Why does a 5-second spike not trigger an alert?**


**Why does a fridge that stays warm for an hour send only one alert?**


**What happens if the Service restarts during an incident?**


## 5. Rules and reports
**How does a rule change apply without restarting the Service?**


**How is "time in safe range" calculated?**


## 6. Testing
**What do our unit tests check, and what bug did they find?**


## 7. Limitations and future work
**What are SenseGuard's current limitations, and what would we add next?**