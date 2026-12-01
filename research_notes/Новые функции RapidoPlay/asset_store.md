# Менеджеры сцен в Unity Asset Store

## Какие функции сверх поиска и избранного уменьшают работу?

### Takeaway

У инструментов этого класса повторяются четыре практичные возможности: доступ ко всем сценам проекта, история недавних действий, клавиатурное управление и additive opening. Это кандидаты для RapidoPlay, а не доказательство востребованности у его конкретного пользователя. Исследование выполнено 2026-12-01 по публичным страницам авторов; ассеты не устанавливались.

### Cited Findings

- **Run Desired Scene**, автор Infinity Code: запускает любую целевую сцену, сохраняя исходный editing setup; есть кнопка запуска у SceneAsset в Project, recent scenes, группы, additive startup и restart. Автор отдельно описывает Shift + double-click как открытие сцены additively и вариант отдельного dockable окна. В истории продукта recent scenes появились в v1.5, поддержка Unity 6.3 — в v1.6, запуск из Project и группы — в v1.7. Это существующие заявленные функции, не предположения по скриншотам. [Пост автора с описанием и changelog](https://discussions.unity.com/t/run-desired-scene-advanced-launcher-scene-manager/925863), [официальный changelog](https://infinity-code.com/products_update/get-changelog.php?asset=Run+Desired+Scene&from=1.0).
- **Scene Hub**, HLM Labs: отдельно показывает Favorites, Recent (до пяти сцен), Build Settings с индексами и Other Project Scenes. Меню строки содержит Open as Additive и Locate in Project. Также заявлены операции добавления в сборку, дублирования и удаления сцен. Переключатель обычных сцен полезен как пример охвата: навигация не ограничена build list. [Страница издателя в Asset Store](https://assetstore.unity.com/packages/tools/utilities/scene-hub-410728).
- **Instant Scene Switcher**, Saad Khawaja: заявлен popup по Ctrl+Alt+S с навигацией стрелками и подтверждением Enter, регистрация через ShortcutManager. Есть именованные presets, GUID-идентификация сцен, синхронизация preset Build Settings и drag-and-drop. В техническом описании продукт editor-only и без внешних зависимостей. Это подтверждает существование лёгкого решения с горячим вызовом списка, но не доказывает качество его реализации. [Страница издателя в Asset Store](https://assetstore.unity.com/packages/tools/utilities/instant-scene-switcher-372028).
- **Advanced Scene Manager 3**, Lazy Solutions: Scene Collections объединяют несколько сцен в повторно используемые setups; Profiles выбирают разные конфигурации; поддержаны additive workflows и persistent scenes. Это более широкий framework с runtime-загрузкой, loading screens и lifecycle handling. Для RapidoPlay полезна идея совместного открытия сцен, но перенос всей архитектуры изменил бы назначение пакета. [Официальная страница продукта](https://lazy.solutions/advanced-scene-manager), [официальный репозиторий документации](https://github.com/Lazy-Solutions/AdvancedSceneManager).

### Inferences

- Наиболее прямой выигрыш даёт **All Project Scenes**: разработчику не нужно добавлять тестовую сцену в сборку только ради доступа через RapidoPlay. Это вывод из наличия отдельного раздела Other Project Scenes у Scene Hub и запуска любой сцены у Run Desired Scene.
- **Recent** дополняет Favorites: временно используемые сцены можно вернуть без предварительной организации. Полезно различать открытие/выбор цели и не загрязнять историю служебными загрузками Play Mode.
- **Additive open** сохраняет уже открытые сцены и поддерживает проекты, где UI, освещение и gameplay редактируются вместе. Это ограниченный editor workflow, самостоятельный относительно runtime framework ASM.
- **Горячие команды и клавиатурная навигация** сокращают путь от редактирования к выбору/запуску; назначение клавиш стоит оставить управляемым штатным ShortcutManager, чтобы учитывать конфликты.

### Gaps

- Asset Store отдаёт сокращённый HTML без description для Scene Hub и Instant Scene Switcher; полные описания доступны в индексированном представлении этих же страниц. Поэтому их функции здесь — заявления издателей, без анализа исходников или ручной проверки.
- Нет измерений экономии времени, отзывов с воспроизводимыми benchmark и данных о числе сцен в реальном проекте пользователя. Такие показатели не утверждаются.

## Что подходит маленькому editor-only пакету Unity 6000.3+?

### Takeaway

Рекомендуемый набор: все сцены проекта, ограниченная история по GUID, команды через Shortcuts и additive opening. Выбор основан на повторяющихся сценариях выше и текущем назначении RapidoPlay; возможность реализации конкретными API должна отдельно проверяться по Unity 6.3.

### Cited Findings

- Instant Scene Switcher прямо заявляет editor-only реализацию без зависимостей и ShortcutManager: это пример подходящего масштаба. [Источник](https://assetstore.unity.com/packages/tools/utilities/instant-scene-switcher-372028).
- У автора Run Desired Scene документированы отдельные scene actions и история, а у ASM — самостоятельный runtime scene framework. [Run Desired Scene](https://discussions.unity.com/t/run-desired-scene-advanced-launcher-scene-manager/925863), [ASM](https://lazy.solutions/advanced-scene-manager).

### Inferences

- Не брать сейчас runtime loading, Addressables, loading screens и automatic persistent managers: они требуют новых контрактов игрового проекта и увеличивают область регрессий.
- Именованные коллекции разумно отложить: это полезная следующая самостоятельная подсистема, требующая сохранения набора, active scene, обработки missing assets и отмены открытия.
- Не копировать toolbar injection сторонних пакетов: RapidoPlay уже использует публичный MainToolbar API. Не переносить delete/duplicate scenes ради заполнения списка фич — они не сокращают основной путь выбора и запуска.
- Исследование не требует покупки или подключения перечисленных продуктов. Реализация должна быть собственной по публичному API, без заимствования исходников коммерческих ассетов.

### Gaps

- Совместимость сторонних продуктов с Unity 6.6 не проверялась. Их заявления о поддержке 6.3 не заменяют статическую и последующую редакторскую проверку RapidoPlay.
