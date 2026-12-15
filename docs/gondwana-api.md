\# Ball Ricoshet — заметка по Gondwana 2.4.3



\## Стек



\- C# / .NET 8

\- Avalonia 11.3.13 — окна, меню, HUD

\- Gondwana 2.4.3 — игровой движок

\- Цель: Android. Windows — отладка.



\## Как устроено



Avalonia (окна/меню/UI)

&#x20;  ↓

AvaloniaBitmapRenderSurfaceControl    ← контрол, куда рисует Gondwana

&#x20;  ↓

BallRicoshetGame : AvaloniaGameHost   ← наш хост, наследуем

&#x20;  ↓

Engine (singleton)  ← сердце движка

&#x20;  ├── Scene (мир)

&#x20;  │     └── SceneLayer\[] (слои, z-order, parallax)

&#x20;  │           └── Tile\[] / Sprite\[]

&#x20;  ├── ViewManager → View\[] → Camera + Viewport

&#x20;  ├── DirectDrawingManager (singleton)   ← прямые рисовалки

&#x20;  ├── Input (Keyboard/Mouse/Touch/Gamepad)

&#x20;  ├── Collisions (AABB, ColliderRegistry, CollisionResolver)

&#x20;  ├── Movement (MovementController)

&#x20;  ├── Audio (NAudio — Windows-only)

&#x20;  ├── Assets (AssetsFile — zip с ресурсами)

&#x20;  └── Tilesheets (Tilesheet, TilesheetRegistry)



\## Жизненный цикл (движок сам вызывает)



При host.Initialize() движок сам проходит по шагам. Мы переопределяем методы:



LoadAssets            ← override: загрузка ресурсов

LoadTilesheets        ← override: тайлсеты

LoadAnimationCycles   ← override: анимации

CreateInitialScene    ← override: вернуть Scene          ← ВАЖНО

CreateInitialViews    ← override: камеры/viewport       ← ВАЖНО

CreateSprites         ← override: спрайты (игрок, шары)

CreateDirectDrawings  ← override: DirectRectangle/Image



\## Порядок запуска игры (критично!)



Сначала показать `GamePanel`, потом `Initialize`. Иначе renderSurface.Bounds = 0×0, viewport схлопнется, рендер в точку.



gamePanel.IsVisible = true;

await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Loaded);

await Task.Delay(100);

\_game = new BallRicoshetGame(renderSurface);

\_game.Initialize(null, null, LogLevel.Warning);



\## Три способа рисовать



| Способ | Для чего | Проблемы |

|---|---|---|

| `Tile` в SceneLayer | Фон, стены, тайловая карта | Нужен Tilesheet |

| `Sprite` | Игрок, шары, бонусы | Нужен Frame из Tilesheet |

| `DirectRectangle` / `DirectImage` | HUD, отладка | SceneLayer сломан в 2.4.3. Работает только View. |



\## Ключевые объекты



Scene:

var scene = new Scene();

scene.AddLayer(cols, rows, tileW, tileH, zOrder, parallax, CoordinateSystemTypes.Orthogonal);

var layer = scene\[0];



View / Camera:

vm.ConfigureSingleFullView(1.0f, 0);

var view = vm.Views\[0];

view.Camera.SnapTo(new PointF(x, y));

view.Camera.FollowCentered(player, ...);

view.Viewport.Resize(w, h);   // ← критично



DirectRectangle (работает только View-режим):

var r = new DirectRectangle(Color.Red, host, view, new Rectangle(x, y, w, h), "name");

r.SetFilled(true);

r.Visible = true;

r.Opacity = 1.0f;

\_rectangles.Add(r);   // ← храним ссылку, иначе GC



Sprite (создаётся через Tilesheet):

var ts = TilesheetRegistry.Instance.LoadFromImageFile("player", "assets/player.png");

var frame = ts.GetFrame(0, 0);

var sprite = new Sprite(layer, frame);

sprite.SetPosition(new Vector2(x, y));

sprite.ZOrder = 10;

\_sprites.Add(sprite);



Движение:

sprite.Movement.SetVelocity(new Vector2(vx, vy));

sprite.Movement.SetLinearDamping(0);   // без трения — для шаров



\## Известные баги 2.4.3



1\. `DirectRectangle` со `SceneLayer` падает — worldBounds cannot be null. Обход: только View-режим.

2\. `Tilesheet` конструкторы internal — использовать TilesheetRegistry.LoadFromImageFile.

3\. `Sprite(SceneLayer, Frame)` может быть internal — если не компилится, использовать DirectImage или Tile.



\## Что помнить



1\. `GamePanel.IsVisible = true` ДО `Initialize`.

2\. Храни ссылки на Sprite и DirectRectangle (поля класса) — иначе GC удалит.

3\. `Viewport.Resize(w, h)` — обязателен после получения размеров.

4\. `Tilesheet` — только через `TilesheetRegistry`, не через new.

5\. `DirectRectangle` — только `View`-режим.

6\. Avalonia-оверлей поверх рендера — для джойстиков и HUD.

7\. NAudio (звук) не работает на Android — нужен другой бэкенд.

8\. `AvaloniaBitmapRenderSurfaceControl` тяжеловат для Android — позже заменить на AvaloniaGpuRenderSurfaceControl.



\## Как вытаскивать API из XML

$xml = "C:\\Users\\timoh\\.nuget\\packages\\gondwana\\2.4.3\\lib\\net8.0\\Gondwana.xml"



\# Все члены класса

Select-String -Path $xml -Pattern 'name="\[MPT]:Gondwana\\.Namespace\\.ClassName\\.' | ForEach-Object { $\_.Line.Trim() }



\## Как объяснять проблему нейронке



1\. Что делаю (одна фраза).

2\. Что не работает (точная ошибка компилятора / стек исключения).

3\. Что уже проверил (XML, лог, размеры).

4\. Что хочу получить (минимальный рабочий код).

5\. Приложить:

&#x20;  - фрагмент XML с сигнатурой

&#x20;  - фрагмент своего кода

&#x20;  - точный текст ошибки



Чем конкретнее — тем быстрее фикс. «Не работает» без деталей — бесполезно.



\## Fork Gondwana — когда стоит



github.com/Isthimius/Gondwana



Стоит: если 1-2 критических бага мешают, и готов мержить свои правки при обновлении.

Не стоит: для мелких хотелок — потеряешь обновления движка.



\## План разработки



Фаза 1: пустая сцена Gondwana в GamePanel         ✅ сделано

Фаза 2: стены арены (Tile или DirectRectangle)

Фаза 3: игрок (Sprite)

Фаза 4: камера следит за игроком

Фаза 5: джойстик ходьбы

Фаза 6: джойстик рывка (dash) + кулдаун

Фаза 7: шары (4 типа) + рикошет

Фаза 8: HUD (счёт, рекорд), Game Over

Фаза 9: SaveSystem, профиль

Фаза 10: разделение проекта на Core/Desktop/Android

Фаза 11: APK, тест на телефоне

Фаза 12: онлайн (аккаунты, матчи)



Разработка по одному маленькому шагу, с проверкой после каждого.

