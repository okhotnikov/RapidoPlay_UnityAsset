# Unity API для новых функций RapidoPlay

Проверено 2026-12-01 по официальной документации 6000.3/6000.6 и UnityCsReference ветки 6000.3. Unity, продукт и тесты не запускались.

## Все сцены проекта и история последних сцен

### Takeaway

Поиск всех сцен и локальная MRU-история реализуются средствами редактора без новых пакетов. Возможность использовать сцену вне Build Profile следует из контракта `playModeStartScene`, но в этой работе не подтверждена запуском.

### Cited Findings

- `AssetDatabase.FindAssets` возвращает GUID, поддерживает фильтр типа и ограничение каталогами. Без `searchInFolders` поиск охватывает и Assets, и Packages. Для пользовательских сцен подходит `FindAssets("t:Scene", new[] { "Assets" })`; поиск внутри ограниченного каталога эффективнее полного. Контракт одинаков в проверенных [6.3](https://docs.unity.com/en-us/engine/6000.3/script-reference/unityeditor/assetdatabase/findassets) и [6.6](https://docs.unity.com/en-us/engine/6000.6/script-reference/unityeditor/assetdatabase/findassets).
- `playModeStartScene` имеет тип `SceneAsset`: Unity загружает указанный ассет вместо открытых сцен. Пример документации разрешает `Assets/Scene3.unity` через AssetDatabase без проверки Build Settings. Требование входить в build list на этих страницах не указано. [6.3](https://docs.unity.com/en-us/engine/6000.3/script-reference/unityeditor/scenemanagement/editorscenemanager/playmodestartscene), [6.6](https://docs.unity.com/en-us/engine/6000.6/script-reference/unityeditor/scenemanagement/editorscenemanager/playmodestartscene).
- `EditorPrefs` предоставляет локальное строковое хранилище предпочтений. Автоматической изоляции по проекту документация не заявляет; ключ следует квалифицировать идентификатором проекта. [EditorPrefs](https://docs.unity.com/en-us/engine/6000.3/script-reference/unityeditor/editorprefs).
- `AssetPathToGUID` по умолчанию возвращает GUID недавно удалённого ассета до закрытия редактора; `OnlyExistingAssets` исключает такие записи. [AssetPathToGUID](https://docs.unity.com/en-us/engine/6000.3/script-reference/unityeditor/assetdatabase/assetpathtoguid).
- `EditorSceneManager.sceneOpened` вызывается после открытия сцены редактором. [sceneOpened](https://docs.unity.com/en-us/engine/6000.3/script-reference/unityeditor/scenemanagement/editorscenemanager/sceneopened).

### Inferences

- Кэшировать каталог при открытии/инвалидации, не искать ассеты на каждом `OnGUI`. Отдельно хранить реальный build index: для сцены вне активного списка показывать отсутствие индекса, а не выдуманный номер.
- MRU: ограниченный список GUID, новое посещение переносит GUID в начало, дубликаты удаляются; хранение отдельно от избранного. Записывать только успешные действия или обработанные `sceneOpened`; не считать неудачный запрос запуска посещением.

### Gaps

- Поведение запуска сцены вне Build Profile и обновление истории при отмене Play Mode требуют последующей проверки в редакторе.

## Additive-открытие с сохранением текущего рабочего набора

### Takeaway

`EditorSceneManager.OpenScene(path, OpenSceneMode.Additive)` добавляет сцену к открытым. Это подходит для загрузки освещения, окружения или служебной сцены без закрытия текущей.

### Cited Findings

- `Additive` добавляет сцену к открытым и загружает её. [OpenSceneMode.Additive](https://docs.unity.com/en-us/engine/6000.3/script-reference/unityeditor/scenemanagement/openscenemode/additive).
- `GetSceneByPath` ищет среди загруженных сцен и возвращает invalid scene, если не найдено; отдельно проверяется `isLoaded`. [GetSceneByPath](https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/scenemanagement/scenemanager/getscenebypath), [isLoaded](https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/scenemanagement/scene/isloaded).
- `SetActiveScene` возвращает false для незагруженной сцены. Активная сцена определяет назначения новых GameObject и настройки освещения; обычная additive-загрузка сохраняет прежнюю активную сцену. [SetActiveScene](https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/scenemanagement/scenemanager/setactivescene).
- `SaveCurrentModifiedScenesIfUserWantsTo` предназначен для операций закрытия сцен: Save/Don't Save возвращают true, Cancel — false. Don't Save ничего не сохраняет. [Метод сохранения](https://docs.unity.com/en-us/engine/6000.3/script-reference/unityeditor/scenemanagement/editorscenemanager/savecurrentmodifiedscenesifuserwantsto).

### Inferences

- Для additive не требуется дополнительный диалог сохранения: существующие сцены не закрываются. Перед добавлением исключать повторную загрузку уже загруженной сцены; `IsValid` одного недостаточно для unloaded-записи в Hierarchy.
- Блокировать открытие в Play Mode, переходе, импорте и компиляции. Активную сцену сохранять, а её смену делать явным действием пользователя.

### Gaps

- Документация не описывает подробно повторный `OpenScene(Additive)` для присутствующей, но unloaded-записи; этот сценарий требует проверки Unity.

## Горячие клавиши и вызов окна выбора

### Takeaway

Для команд Play Selected/Play First подходит штатный Shortcut Manager. Вызов существующего `PopupWindow` непосредственно из shortcut требует осторожности с координатами.

### Cited Findings

- `ShortcutAttribute` регистрирует static-метод без аргументов либо с `ShortcutArguments`; доступны optional context и default binding. [6.3](https://docs.unity.com/en-us/engine/6000.3/script-reference/unityeditor/shortcutmanagement/shortcutattribute), [6.6](https://docs.unity.com/en-us/engine/6000.6/script-reference/unityeditor/shortcutmanagement/shortcutattribute).
- `IShortcutContext.active` задаёт условия активности; контекст необходимо зарегистрировать через ShortcutManager. [IShortcutContext](https://docs.unity.com/en-us/engine/6000.3/script-reference/unityeditor/shortcutmanagement/ishortcutcontext).
- В UnityCsReference 6000.3 `PopupWindow.Show` допускает `Event.current == null`, однако `Init` всегда переводит activatorRect через `GUIUtility.GUIToScreenRect`. Setter `PopupWindowContent.editorWindow` — internal, а popup content не переживает assembly reload. [Исходник Unity](https://raw.githubusercontent.com/Unity-Technologies/UnityCsReference/6000.3/Editor/Mono/GUI/PopupWindow.cs).
- Публичный `EditorWindow.ShowAsDropDown(Rect, Vector2)` предоставляет отдельный путь для собственного окна. [ShowAsDropDown](https://docs.unity.com/en-us/engine/6000.3/script-reference/unityeditor/editorwindow/showasdropdown).

### Inferences

- Переиспользовать обработчики toolbar для shortcut/menu команд; проверять состояние редактора внутри действия независимо от контекста. Не назначать рискованные глобальные биндинги вслепую: отсутствие default binding сохраняет доступность назначения через Shortcuts.
- Для окна из shortcut предпочтителен собственный EditorWindow с общим renderer; не присваивать internal setter и не опираться на непроверенную конверсию GUI-координат вне `OnGUI`.

### Gaps

- Геометрия popup, конфликты назначений и фокус клавиатуры требуют проверки редактором на целевых ОС.
