# UI
select-constuct-juggernaut = Джаггернаут
select-constuct-wraith = Фантом
select-constuct-artificer = Созидатель
select-constuct-proteon = Пилон
select-constuct-idol = Айдол

select-spell-stun = Ошеломление
    Оглушает, ослепляет и лишает цель возможности говорить.
select-spell-teleport = Телепорт
    Телепортирует цель к первой руне телепортации.
select-spell-electromagnetic-pulse = Электромагнитный импульс
    Создаёт электромагнитный импульс, выводящий из строя электронику поблизости.
select-spell-shadow-shackles = Теневые оковы
    Сковывает цель наручниками и временно лишает возможности говорить
select-spell-twisted-construction = Искажённое строительство
    Преобразует шлюзы и материалы в конструкции и ресурсы культа.
select-spell-summon-equipment = Призыв снаряжения
    Призывает комплект снаряжения культа на выбранного культиста.
select-spell-summon-dagger = Призыв кинжала
    Призывает ритуальный кинжал вашего божества.
select-spell-hallucinations = Галлюцинации
    Вызывает у цели галлюцинации на 30 секунд.
select-spell-conceal-presence = Маскировка присутствия
    Позволяет скрыть присутствие рун и построек от окружающих.
select-spell-blood-rites = Кровавый обряд
    Позволяет собирать кровь, лечить союзников и создавать кровавые заклинания.

select-blood-orb = Кровавая Сфера
select-blood-recharge = Кровавая Перезарядка
select-blood-spear = Кровавое Копье
select-blood-bolt-barrage = Кровавый Шквал Болтов

offering-rune = Руна Предложения
offering-rune-desc = Конвертирует нормального члена экипажа в культиста, исцеляя его от физических и ожоговых повреждений. Также создаёт ритуальный кинжал. Если цель мертва, непригодна для конвертации или имеет имплант "Защита разума", она гибнет, оставляя камень душ. Позволяет приносить в жертву низших существ для накопления зарядов возрождения.
teleport-rune = Руна Телепорта
teleport-rune-desc = Телепортирует объекты и людей на другую случайную руну телепортации. Может быть использована для достаточно быстрой транспортировки.
empowering-rune = Руна Усиления
empowering-rune-desc = Позволяет дополнительно подготовить 4 доступных заклинания и снижает время их подготовки.
revive-rune = Руна Возрождения
revive-rune-desc = Позволяет воскрешать павших культистов, используя глобальные заряды, накопленные при жертвоприношениях на руне предложения. Также можно пробуждать кататоников (ССД) новой душой.
barrier-rune = Руна Барьера
barrier-rune-desc = Создаёт защитный барьер с 100 здоровья, который можно активировать или деактивировать, но каждое использование наносит урон заклинателю.
summoning-rune = Руна Призыва
summoning-rune-desc = Вызывает на руну живого культиста, после чего руна стирается. Работает только на станции.
bloodboil-rune = Руна Вскипания Крови
bloodboil-rune-desc = Высасывает здоровье у заклинателей и наносит мощный урон всем, кто видит руну. Не действует на существа без крови.
spiritrealm-rune = Руна Царства Духов
spiritrealm-rune-desc = Позволяет самому стать духом, чтобы координировать культ.
ritual-dimensional-rending-rune = Ритуал Разрыва Измерений
ritual-dimensional-rending-rune-desc = Вызывает Одно из божеств крови через пространственный разрыв.

revive-offering-count = Принесено [color=#880000]{ $offerings }[/color] { $offerings ->
    [one]жертва
    [few]жертвы
    *[other]жертв
}.
revive-alive-count = Возрождение доступно ещё [color=#880000]{ $alive }[/color] { $alive ->
    [one]раз
    [few]раза
    *[other]раз
}.
blood-rites-count = Собрано [color=#880000]{ $blood }[/color] { $blood ->
    [one]единица крови
    [few]единицы крови
    *[other]единиц крови
}.
revive-need-more = Нужно ещё [color=#880000]{ $needed }[/color] { $needed ->
    [one]жертва
    [few]жертвы
    *[other]жертв
}.

runes-ui-default-title = Руна призыва

# System
blood-cultist-eyes-glow-examined = [color=red]Глаза {$name} созерцают неестественным цветом, это не к добру...[/color]
blood-cult-first-warning = Ваши глаза начали полыхать заревом крови
blood-cult-second-warning = Кровавая пентаграмма образуется над вами, это знак к действию
blood-dagger-failed-interact = кинжал выскальзывает из вашей руки лезвием нанося увечья
blood-sharpener-success = точило обратилось в прах
blood-sharpener-failed = оружие уже было заточено
blood-cult-failed-attack = вы не можете навредить членам культа
stone-soul-empty = камень души пустой
stone-soul-already-summoned = душа уже была призвана
stone-soul-summoned = душа призвана
stone-soul-retracted = душа возвратилось в камень
veil-shifter-examined = Осталось {$count} зарядов
blood-curse-failed = кровавое проклятие не удалось
blood-veil-shifter-failed = ничего не произошло
blood-construct-no-mind = камень души пустой
blood-construct-failed = конструкт пустой
blood-construct-succses = конструкт призван
blood-structure-failed = взаимодействие будет возможно через { $time } секунд

blood-cult-dagger-not-found = кинжала не существует
blood-cult-dagger-recalled = кинжал образуется перед вами
blood-cult-blood-dagger-exists = вы уже имеете кинжал
blood-cult-rites-cooldown = Заклинание станет доступно через {$seconds} сек.
blood-orb-dialog-title = Передача крови
blood-orb-dialog-prompt = Количество
blood-orb-invalid-input = Невозможное значение, укажите числовое значение, которое хотите передать
blood-orb-not-enough-blood = У вас не достаточно собранной крови
blood-orb-success = Вы выделили { $amount } единиц крови
blood-orb-absorbed = сфера растекается в лужу крови и поглащается
blood-cult-recharge-failed = недостаточно крови для перезарядки...
blood-cult-spear-failed = недостаточно крови для призыва копья
cult-spear-not-found = кровавого копья не существует
cult-spear-too-far = расстояние до копья слишком велико
cult-spear-recalled = копье образуется перед вами
blood-cult-bolt-barrage-failed = недостаточно крови для призыва...
blood-cult-shadow-shackles-failed = ничего не произошло
blood-cult-twisted-failed = ничего не произошло
blood-cult-blood-rites-failed = ничего не произошло
blood-cult-spell-failed = ничего не произошло
blood-cult-teleport-failed = отсутствует руна телепортации!

rune-ritual-failed = ритуал не может быть начат
rune-select-complete = надрезав свою руку вы начертали руну
rune-cant-draw-in-locker = тут слишком мало места!
ritual-activate-too-soon = РИТУАЛ МОЖНО БУДЕТ НАЧАТЬ ПОВТОРНО ЧЕРЕЗ { $time } СЕКУНД
ritual-activate-failed = НЕВОЗМОЖНО НАЧАТЬ РИТУАЛ
rune-activate-failed = невозможно активировать руну
blood-ritual-warning = Образы древнего богоподобного существа соединяюстя воедино { $location }. Прервите ритуал любой целой, пока станция не была уничтожена!
blood-ritual-activate-warning = Был обнаружен сдвиг пространства { $location }. Прекратите распространение всеми доступными средствами. Ожидаемое расширение через 90 секунд.
ritual-failed = РИТУАЛ ПРОВАЛИ

blood-cultist-offering-message = Mah'weyh pleggh at e'ntrath!
blood-cultist-teleport-message = Sas'so c'arta forbici!
blood-cultist-empowering-message = H'drak v'loso, mir'kanas verbot!
blood-cultist-revive-message = Pasnar val'keriam usinar. Savrae ines amutan. Yam'toth remium il'tarat!
blood-cultist-barrier-message = Khari'd! Eske'te tannin!
blood-cultist-summoning-message = N'ath reth sh'yro eth d'rekkathnor!
blood-cultist-bloodboil-message = Dedo ol'btoh!
blood-cultist-spiritrealm-message = Gal'h'rfikk harfrandid mud'gib!
blood-cultist-ritual-message = TOK-LYR RQA-NAP G'OLT-ULOFT!
blood-cultist-default-message = Durn'koth ya'riska thol'mar!

blood-cult-on-equip-hand = Ваша рука теряет возможность сжаться в кулак из-за проклятия и вы роняете предмет.
blood-cult-on-equip = Одежда слетает с вас, как только вы её надели из-за проклятия.
