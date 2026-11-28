# Промты для Meshy.ai — 3D-модели для игры «Alien Defense MR»

Документ содержит готовые промты на английском языке (Meshy лучше всего понимает именно английский) в едином **стилизованном Sci-Fi стиле** (под настольный Mixed Reality Tower Defense для Meta Quest 3).

---

## Рекомендуемые настройки в Meshy (для Meta Quest 3)

- **Art Style:** `Stylized` (или `Sci-Fi`, `Sculpture` -> текстурирование PBR) — стилизованные модели выглядят аккуратно на столе в MR и меньше нагружают шлем.
- **Target Polycount:** `Low` или `Medium` (**3 000 – 8 000 треугольников** на объект, чтобы Quest 3 держал стабильные 72–90 FPS).
- **Pose (для людей и ходячих пришельцев):** обязательно включайте `A-Pose` или `T-Pose` (уже прописано в промтах), чтобы потом за 1 минуту анимировать их через **Mixamo**.
- **Формат экспорта:** `.glb` или `.fbx` (для Unity лучше всего `.fbx` с встроенными текстурами, либо `.glb` с пакетом glTFast).
- **Negative Prompt (если поле доступно):** `blurry, low quality, floating detached parts, smoke, laser beams, background, ground plane, text, watermark`.

---

## 1. Ядро и база (Core & Base)

### 1.1. Ядро — Флаг базы (Core Flag Beacon)
**Роль в игре:** Главный объект, который игрок ставит на стол первым. Враги идут к нему.
> **Промт для Meshy:**
> `Stylized sci-fi futuristic energy flag beacon on a heavy hexagonal metal pedestal, glowing cyan energy crystal at the top of the flagpole, holographic-style solid banner flag, tabletop miniature game asset, clean silhouette, PBR textures, centered, isolated on white background`

### 1.2. Энергетическая баррикада (Energy Barricade) *(доп. идея)*
**Роль в игре:** Заграждение на столе, задерживающее ходячих пришельцев.
> **Промт для Meshy:**
> `Stylized sci-fi tabletop defense barricade, compact futuristic armored wall barrier with glowing blue energy shield panels between dark metallic pillars, low-poly game asset, sturdy flat base, clean geometry, isolated on white background`

---

## 2. Защитные турели и установки (Defenses)

### 2.1. Автоматическая пушка (Cannon Turret)
**Роль в игре:** Базовая турель на столе, стреляет снарядами по ходячим врагам.
> **Промт для Meshy:**
> `Stylized sci-fi twin-barrel cannon turret on a compact round armored base, heavy orange and dark gunmetal plating, glowing yellow power core on the back, tabletop tower defense miniature, chunky readable shapes, game-ready 3D asset, isolated on white background`

### 2.2. Лазерная башня (Laser Tower)
**Роль в игре:** Башня с непрерывным лазерным лучом высокого урона.
> **Промт для Meshy:**
> `Stylized sci-fi laser defense tower, sleek futuristic spire on a hexagonal base, glowing crimson red focusing crystal lens mounted at the top between three metallic prongs, dark steel and white armor panels, tabletop tower defense game asset, clean geometry, isolated on white background`

### 2.3. Ракетная установка (Rocket / Missile Launcher Turret)
**Роль в игре:** Мощная турель с уроном по площади (сплеш) по группам пришельцев.
> **Промт для Meshy:**
> `Stylized sci-fi missile launcher turret, compact armored rotating pod with six rocket tubes loaded with red-tipped warheads, military olive and dark grey metal with hazard yellow stripes, sturdy circular tabletop base, tower defense game asset, isolated on white background`

### 2.4. Крио-башня / Замедлитель (Cryo / EMP Tower)
**Роль в игре:** Замедляет врагов вокруг себя ледяными/ЭМИ импульсами.
> **Промт для Meshy:**
> `Stylized sci-fi cryo freeze tower, futuristic cylindrical frost generator with glowing ice-blue energy coils and frosted metallic fins, sturdy round base, tabletop tower defense miniature, clean stylized PBR textures, isolated on white background`

### 2.5. Тесла-вышка (Tesla Coil Tower) *(доп. идея)*
**Роль в игре:** Бьёт цепной молнией сразу по 2–3 врагам.
> **Промт для Meshy:**
> `Stylized sci-fi tesla coil defense tower, copper and dark iron spire with stacked induction rings and a glowing electric cyan orb on top, sturdy hexagonal tabletop base, tower defense game asset, isolated on white background`

---

## 3. Модельки людей — защитников (Human Defenders)

*(Можно ставить на стол как мини-отряды/стрелков рядом с флагом или использовать как живых операторов турелей).*

### 3.1. Космический пехотинец / Солдат (Sci-Fi Space Marine)
**Роль в игре:** Пехотинец-защитник на столе, отстреливающий пришельцев из винтовки.
> **Промт для Meshy:**
> `Stylized sci-fi human space marine soldier in futuristic white and blue armored exosuit, closed helmet with glowing cyan visor, sturdy boots, heroic tabletop miniature proportions, standing in A-pose, clean game-ready character model, isolated on white background`

### 3.2. Инженер базы (Sci-Fi Base Engineer)
**Роль в игре:** Персонаж-поддержка (может чинить ядро или усиливать турели).
> **Промт для Meshy:**
> `Stylized sci-fi human space engineer character wearing orange and grey tech suit, utility backpack with glowing battery cells, protective goggles on helmet, heroic tabletop miniature proportions, standing in A-pose, game-ready 3D character, isolated on white background`

### 3.3. Снайпер-разведчик (Sci-Fi Scout Sniper) *(доп. идея)*
**Роль в игре:** Дальнобойный защитник на столе.
> **Промт для Meshy:**
> `Stylized sci-fi futuristic human sniper trooper in sleek dark grey tactical armor with glowing green visor scope and short armored cloak, tabletop miniature proportions, standing in A-pose, clean game-ready 3D character, isolated on white background`

---

## 4. Наземные инопланетяне (Ground Aliens)

### 4.1. Обычный инопланетянин-пехотинец (Ground Alien Grunt)
**Роль в игре:** Основной ходячий враг, выбегающий из настольных порталов.
> **Промт для Meshy:**
> `Stylized sci-fi green alien invader soldier, large head with glowing red eyes, small antennae, purple futuristic light armor vest, three-fingered hands, slightly cartoonish menacing tabletop miniature style, standing in A-pose, game-ready 3D character, isolated on white background`

### 4.2. Быстрый пришелец-бегун (Fast Alien Swarmer) *(доп. идея)*
**Роль в игре:** Мелкий и очень быстрый враг, которого сложно остановить без крио-башни.
> **Промт для Meshy:**
> `Stylized sci-fi small alien insectoid creature, sleek neon-green and purple carapace, four legs, glowing yellow eyes, agile predatory silhouette, tabletop miniature game enemy, clean low-poly geometry, isolated on white background`

### 4.3. Тяжёлый инопланетянин-танк (Heavy Alien Brute) *(доп. идея)*
**Роль в игре:** Бронированный мини-босс с большим запасом HP.
> **Промт для Meshy:**
> `Stylized sci-fi heavy armored alien brute monster, bulky muscular purple alien in thick dark metallic shoulder armor with glowing magenta power core on chest, menacing tabletop miniature proportions, standing in A-pose, game-ready 3D character, isolated on white background`

---

## 5. Летающие тарелки с инопланетянами (Flying Saucers — сбивать руками!)

### 5.1. Классическая тарелка с пришельцем (Classic UFO with Alien Pilot)
**Роль в игре:** Основной летающий враг, вылетает из порталов на стенах. Игрок сбивает его руками в воздухе.
> **Промт для Meshy:**
> `Stylized sci-fi retro-futuristic UFO flying saucer with a cute menacing green alien pilot visible inside a clear round dome cockpit on top, metallic silver disc hull with glowing neon-green rim lights, compact tabletop game asset, clean geometry, isolated on white background`

### 5.2. Боевая штурмовая тарелка (Armored Assault UFO) *(доп. идея)*
**Роль в игре:** Более крепкая тарелка для поздних волн (требует сильного удара или 2 ударов рукой).
> **Промт для Meshy:**
> `Stylized sci-fi armored alien attack UFO flying saucer, dark metallic angular disc with glowing red energy thrusters and purple alien commander inside transparent top cockpit dome, side mini blasters, game-ready 3D model, isolated on white background`

### 5.3. Инопланетный дрон-разведчик (Alien Hover Drone) *(доп. идея)*
**Роль в игре:** Маленький быстрый летающий враг, летящий стайкой.
> **Промт для Meshy:**
> `Stylized sci-fi alien floating spherical drone, dark purple metallic shell with a single large glowing red cyclops eye lens and three small floating fin stabilizers, game-ready 3D asset, isolated on white background`

---

## 6. Порталы и игровые объекты (Portals & Props)

### 6.1. Портал на стене (Vertical Wall Alien Portal)
**Роль в игре:** Появляется на стенах комнаты; оттуда вылетают космические тарелки.
> **Промт для Meshy:**
> `Stylized sci-fi alien stargate portal ring, ornate dark alien metal circular frame with glowing blue and purple alien runes and energy conduits, open empty center hole, clean game-ready 3D asset, front view, isolated on white background`

### 6.2. Портал на столе (Horizontal Surface Portal)
**Роль в игре:** Появляется на поверхности стола; оттуда выбегают ходячие пришельцы.
> **Промт для Meshy:**
> `Stylized sci-fi alien warp pad portal ring lying flat, circular metallic alien rim with glowing magenta energy crystals around the edge, low profile tabletop game prop, clean geometry, isolated on white background`

### 6.3. Энергетический кристалл / Ресурс (Energy Crystal Pickup) *(доп. идея)*
**Роль в игре:** Можно спавнить как выпадающую награду с врагов (игрок хватает рукой или получает энергию).
> **Промт для Meshy:**
> `Stylized sci-fi glowing cyan energy crystal cluster in a small metallic sci-fi containment ring, tabletop game collectible prop, clean low-poly geometry, isolated on white background`

---

## 7. Как потом быстро вставить модели в ваш Unity-проект

1. Скачайте готовые модели из Meshy в формате **FBX** (с текстурами) и положите их в папку `Assets/AlienDefense/Models/`.
2. Откройте нужный префаб в `Assets/AlienDefense/Prefabs/` (например, `CannonTurret.prefab`, `FlyingSaucer.prefab`, `GroundAlien.prefab`).
3. Перетащите вашу 3D-модель внутрь дочернего объекта `Visuals` / `TurretHead` / `SaucerDisk`, подгоните `Scale` под размер примитива (обычно `0.05 – 0.15` для настольного масштаба), а старые примитивы-кубы/цилиндры просто выключите или удалите.
4. Для людей и ходячих пришельцев: загрузите FBX на **mixamo.com**, выберите анимацию `Running` / `Walking` / `Idle` и скачайте обратно в Unity — персонажи сразу начнут бегать и стрелять!
