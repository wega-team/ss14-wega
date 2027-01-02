# Машина сканирования разума (речь машины)
mind-scan-machine-inserted = Субъект зафиксирован. Инициирую протокол седации.
mind-scan-machine-occupant-entered = Попав в устройство вы чувствуете колющую боль в своей голове и... засыпаете...
mind-scan-machine-scan-start = Сканирование разума начато!
mind-scan-machine-stage-1 = Анализ нервной системы пациента: { $occupantName }
mind-scan-machine-stage-2 = { $percent }%
mind-scan-machine-stage-3 = { $percent }%
mind-scan-machine-stage-complete = Сканирование разума — Задача завершена!
mind-scan-machine-no-ninja = Ошибка: оператор не найден. Прерывание сканирования.
mind-scan-machine-no-warp = Ошибка: маяки телепортации не обнаружены.
mind-scan-machine-teleported = Субъект телепортирован к маяку.
mind-scan-machine-ninja-self-insert = Ты же не такой идиот, чтобы лезть туда самому?!

# Машина сканирования разума (результаты сканирования задания)
mind-scan-machine-no-objective = Ошибка: задание на похищение не найдено.
mind-scan-machine-already-complete = Задание уже выполнено.
mind-scan-machine-no-mind = У субъекта нет обнаруживаемого разума.
mind-scan-machine-dead = ОШИБКА! Пациент МЁРТВ! Отмена сканирования!
mind-scan-machine-no-player = У субъекта нет активного оператора.
mind-scan-machine-not-humanoid = Субъект не является гуманоидом.
mind-scan-machine-wrong-job = ОШИБКА! Профессия пациента не совпадает с требуемыми кланом. Отмена сканирования!
mind-scan-machine-already-scanned = ОШИБКА! Пациент уже сканировался ранее! Отмена сканирования!
mind-scan-machine-target-found = Пациенту известна ценная информация! Данные переданы клану! Отличная работа, { $ninjaName }!
mind-scan-machine-enough-scans = Пациенту известна ценная информация! Данные переданы клану! Отличная работа, { $ninjaName }!
mind-scan-machine-scan-recorded = Пациенту неизвестна требуемая клану информация! И всё же были получены ценные обрывки информации... Продолжайте поиски!

# Машина сканирования разума (интерфейс)
mind-scan-machine-verb-eject = Извлечь субъекта
mind-scan-machine-window-title = Машина сканирования разума
mind-scan-machine-label-name = Имя:
mind-scan-machine-label-status = Статус:
mind-scan-machine-label-damage = Урон:
mind-scan-machine-button-scan = Начать сканирование
mind-scan-machine-button-scanning = Сканирование...
mind-scan-machine-button-eject = Открыть камеру
mind-scan-machine-button-teleport = Телепортировать субъекта
mind-scan-machine-scanned-header = Обработанные субъекты
mind-scan-machine-no-patient = Субъект отсутствует
mind-scan-machine-no-scanned = Субъекты ещё не просканированы.
mind-scan-machine-status-alive = Жив
mind-scan-machine-status-dead = Мёртв
mind-scan-machine-damage-unit = брт.
mind-scan-machine-unknown = Неизвестно

# Телепортационная консоль
ninja-teleconsole-window-title = Консоль дальней телепортации
ninja-teleconsole-prompt = Ретранслятор дальнего прыжка готов. Цель: станция.
    Начать VOID-сдвиг трансляцию? (Осторожно! Требуются внутренние баллоны!)
ninja-teleconsole-warning = ⚠ ВНИМАНИЕ: В точке назначения обнаружен человек!
ninja-teleconsole-warning-named = ⚠ ВНИМАНИЕ: В районе "{ $location }" обнаружен человек!
ninja-teleconsole-button-yes = Да
ninja-teleconsole-button-no = Нет
ninja-teleconsole-teleported = VOID-Shift: трансляция успешна.
ninja-teleconsole-no-warp = Ошибка: маяки телепортации не обнаружены.
ninja-teleconsole-unauthorized = ОШИБКА! Неавторизованный пользователь!

# Машина анализа крови
ninja-blood-scan-window-title = Машина анализа крови
ninja-blood-scan-section-samples = Образцы
ninja-blood-scan-help-tooltip =
    Добавьте три образца крови.
    Машина настроена на работу с кровью существ и условиями, поставленными кланом.
    Реагенты, им не соответствующие, не примутся, или сканирование не будет успешным.
ninja-blood-scan-slot-empty = Нет реагента
ninja-blood-scan-slot-blood = Кровь
ninja-blood-scan-button-scan = Начать сканирование
ninja-blood-scan-button-scanning = Сканирование...
ninja-blood-scan-button-eject = Извлечь
ninja-blood-scan-progress-idle = Режим ожидания
ninja-blood-scan-progress-loading = Загрузка { $percent }%

ninja-blood-scan-register-success = Пользователь { $name } зарегистрирован. Готов к сканированию.
ninja-blood-scan-no-objective = Ваш клан не требует от вас образцов крови в данный момент.
ninja-blood-scan-already-complete = Ваша миссия уже выполнена.
ninja-blood-scan-need-ninja = ОШИБКА! НЕСАНКЦИОНИРОВАННЫЙ ПОЛЬЗОВАТЕЛЬ!
ninja-blood-scan-need-register = Пожалуйста, коснитесь терминала рукосканера машины для регистрации.
ninja-blood-scan-busy = Сканирование в процессе. Пожалуйста, подождите.
ninja-blood-scan-full = Все три слота заняты.
ninja-blood-scan-not-blood = В этом контейнере нет чистого реагента крови.
ninja-blood-scan-inserted = Пробирка { $vial } помещена в слот { $slot }.

ninja-blood-scan-say-loading = Загрузка образцов...
ninja-blood-scan-say-duplicate = Ошибка! Дубликат образца в слоте { $slot }! Замените на уникальный образец.
ninja-blood-scan-say-no-mind = Ошибка! Образец { $slot } принадлежит существу без обнаруживаемого сознания!
ninja-blood-scan-say-not-vampire = Оповещение! Образец { $slot } не принадлежит вампиру!
ninja-blood-scan-say-success = Сканирование успешно! Задача выполнена. Реагенты извлечены...
ninja-blood-scan-say-some-failed = Сканирование окончено! Некоторые образцы не подходят. Продолжайте поиск.
ninja-blood-scan-say-not-enough = Ошибка! Недостаточно образцов! Все три слота должны быть заполнены.

ninja-blood-scan-vampire-protection-granted = В системах костюма появилась новая директива — частичная защита от способностей вампиров активирована!
