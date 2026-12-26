using System;
using System.Collections.Generic;

namespace BetterTogether
{
    // Translations into the game's other languages (besides PL and EN, which are in the code at Mod.T).
    // Key = the English text from Mod.T; missing entry → stays English.
    // Order: de, es, fr, ko, pt (Brazilian), ru, zh (simplified), like the list of languages in the game.
    internal static class Translations
    {
        private static readonly string[] Languages = { "de", "es", "fr", "ko", "pt", "ru", "zh" };
        private static Dictionary<string, string[]> dictionary;

        internal static string Get(string en, string language)
        {
            try
            {
                int i = Array.IndexOf(Languages, language);
                if (i < 0) return en;
                if (dictionary == null) dictionary = Build();
                return dictionary.TryGetValue(en, out var t) && i < t.Length && !string.IsNullOrEmpty(t[i]) ? t[i] : en;
            }
            catch { return en; }
        }

        private static void D(Dictionary<string, string[]> d, string en, params string[] t) => d[en] = t;

        private static Dictionary<string, string[]> Build()
        {
            var d = new Dictionary<string, string[]>();
            D(d, "Welcome to {0}!", "Willkommen bei {0}!", "¡Bienvenido a {0}!", "Bienvenue dans {0} !", "{0}에 오신 것을 환영합니다!", "Bem-vindo ao {0}!", "Добро пожаловать в {0}!", "欢迎使用 {0}！");
            D(d, "{0} – updated to {1}", "{0} – aktualisiert auf {1}", "{0}: actualizado a {1}", "{0} – mis à jour en {1}", "{0} – {1}(으)로 업데이트됨", "{0} – atualizado para {1}", "{0} – обновлено до {1}", "{0} 已更新到 {1}");
            D(d, "Welcome to NerdTV mods!", "Willkommen bei den NerdTV-Mods!", "¡Bienvenido a los mods de NerdTV!", "Bienvenue dans les mods NerdTV !", "NerdTV 모드에 오신 것을 환영합니다!", "Bem-vindo aos mods da NerdTV!", "Добро пожаловать в моды NerdTV!", "欢迎使用 NerdTV 模组！");
            D(d, "NerdTV mods – what's new", "NerdTV-Mods – was ist neu", "Mods de NerdTV: novedades", "Mods NerdTV – nouveautés", "NerdTV 모드 – 새로운 점", "Mods da NerdTV – novidades", "Моды NerdTV – что нового", "NerdTV 模组——更新内容");
            D(d, "What's new:", "Neu:", "Novedades:", "Nouveautés :", "새로운 점:", "Novidades:", "Что нового:", "更新内容：");
            D(d, "New", "Neu", "Nuevo", "Nouveau", "신규", "Novo", "Новый", "新");
            D(d, "Remind me later", "Später erinnern", "Recordármelo más tarde", "Me le rappeler plus tard", "나중에 알림", "Lembrar depois", "Напомнить позже", "稍后提醒");
            D(d, "Don't show again", "Nicht mehr anzeigen", "No volver a mostrar", "Ne plus afficher", "다시 보지 않기", "Não mostrar novamente", "Больше не показывать", "不再显示");
            D(d, "• For other mods: they can now ask whether an adult is only going along with a child (for example to the playground).\n• Tourist children no longer drive on trips around the city: they walk or use public transport (highway connections and places you can't walk to are unchanged).",
                "• Für andere Mods: Sie können jetzt abfragen, ob ein Erwachsener nur ein Kind begleitet (zum Beispiel zum Spielplatz).\n• Touristenkinder fahren in der Stadt nicht mehr selbst Auto: Sie gehen zu Fuß oder nehmen Bus und Bahn (Autobahnanschlüsse und zu Fuß unerreichbare Orte bleiben unverändert).",
                "• Para otros mods: ahora pueden consultar si un adulto solo acompaña a un niño (por ejemplo al parque infantil).\n• Los niños turistas ya no conducen en sus trayectos por la ciudad: van a pie o en transporte público (los accesos por autopista y los sitios sin camino a pie no cambian).",
                "• Pour les autres mods : ils peuvent maintenant demander si un adulte ne fait qu’accompagner un enfant (par exemple à l’aire de jeux).\n• Les enfants touristes ne conduisent plus en ville : ils marchent ou prennent les transports en commun (les accès autoroutiers et les lieux inaccessibles à pied ne changent pas).",
                "• 다른 모드용: 어른이 아이를 따라가기만 하는지(예: 놀이터) 이제 확인할 수 있습니다.\n• 관광객 어린이는 이제 도시 안에서 운전하지 않고 걷거나 대중교통을 이용합니다(고속도로 연결과 걸어갈 수 없는 곳은 그대로입니다).",
                "• Para outros mods: agora eles podem consultar se um adulto está apenas acompanhando uma criança (por exemplo, ao parquinho).\n• Crianças turistas não dirigem mais pela cidade: vão a pé ou de transporte público (acessos por rodovia e lugares sem caminho a pé continuam iguais).",
                "• Для других модов: теперь они могут узнать, что взрослый лишь сопровождает ребёнка (например, на детскую площадку).\n• Дети туристов больше не водят машину по городу: они идут пешком или едут на общественном транспорте (въезды по шоссе и места без пешего пути без изменений).",
                "• 面向其他模组：现在可以查询某位成年人是否只是在陪孩子（例如去游乐场）。\n• 游客中的儿童在城内不再自己开车：改为步行或乘坐公共交通（高速公路出入口和无法步行到达的地点保持不变）。");
            D(d, "• With the Real Time mod: children no longer ride to school with a parent in the afternoon. A parent driving to a late shift (around 4 PM) took the child to school after classes, because the mod did not check the time. With Real Time, children now only get in between 4 and 10 AM. Nothing changes without Real Time.", "• Mit der Mod Real Time: Kinder fahren nachmittags nicht mehr mit einem Elternteil zur Schule. Wer zur Spätschicht fuhr (gegen 16 Uhr), nahm das Kind nach Schulschluss mit, weil die Mod die Uhrzeit nicht prüfte. Mit Real Time steigen Kinder jetzt nur noch zwischen 4 und 10 Uhr ein. Ohne Real Time ändert sich nichts.", "• Con el mod Real Time: los niños ya no van al colegio con sus padres por la tarde. Quien iba al turno de tarde (hacia las 16:00) llevaba al niño después de clase, porque el mod no miraba la hora. Con Real Time, los niños ahora solo suben entre las 4:00 y las 10:00. Sin Real Time no cambia nada.", "• Avec le mod Real Time : les enfants ne vont plus à l’école avec un parent l’après-midi. Un parent qui partait travailler vers 16 h emmenait l’enfant après les cours, car le mod ne regardait pas l’heure. Avec Real Time, les enfants ne montent plus qu’entre 4 h et 10 h. Sans Real Time, rien ne change.", "• Real Time 모드 사용 시: 아이들이 더 이상 오후에 부모와 함께 등교하지 않습니다. 오후 근무(약 16시)를 하러 가는 부모가 수업이 끝난 뒤 아이를 학교에 데려갔는데, 모드가 시간을 확인하지 않았기 때문입니다. 이제 Real Time에서는 4시~10시에만 아이가 탑니다. Real Time이 없으면 달라지는 것이 없습니다.", "• Com o mod Real Time: as crianças não vão mais à escola com um dos pais à tarde. Quem ia para o turno da tarde (por volta das 16h) levava a criança depois das aulas, porque o mod não verificava a hora. Com Real Time, as crianças agora só entram no carro entre 4h e 10h. Sem Real Time nada muda.", "• С модом Real Time: дети больше не едут в школу с родителем днём. Родитель, ехавший на вечернюю смену (около 16:00), вёз ребёнка в школу после уроков, потому что мод не смотрел на время. Теперь с Real Time дети садятся в машину только с 4:00 до 10:00. Без Real Time ничего не меняется.", "• 使用 Real Time 模组时：孩子不再在下午随家长去学校。上晚班（约 16 点）的家长会在放学后送孩子去学校，因为模组没有检查时间。现在使用 Real Time 时，孩子只在 4 点到 10 点之间上车。没有 Real Time 则没有变化。");
            D(d, "• Groups now really walk close together. Before, each person walked at their own pace, so families and tourists were often 3–5 m apart. Now everyone keeps the same pace and walks in pairs, about 1 m apart.",
                "• Gruppen gehen jetzt wirklich nah beieinander. Vorher ging jeder in seinem eigenen Tempo, deshalb waren Familien und Touristen oft 3–5 m voneinander entfernt. Jetzt halten alle dasselbe Tempo und gehen paarweise, etwa 1 m voneinander entfernt.",
                "• Los grupos ahora caminan realmente juntos. Antes cada persona iba a su propio ritmo, así que las familias y los turistas solían ir a 3–5 m unos de otros. Ahora todos llevan el mismo ritmo y caminan en parejas, a 1 m aproximadamente.",
                "• Les groupes marchent maintenant vraiment ensemble. Avant, chacun marchait à son rythme, si bien que les familles et les touristes étaient souvent à 3–5 m les uns des autres. Maintenant, tous gardent la même allure et marchent par deux, à environ 1 m.",
                "• 이제 그룹이 정말로 가까이 붙어서 걷습니다. 이전에는 각자 자기 속도로 걸어서 가족과 관광객이 3~5 m씩 떨어지는 일이 많았습니다. 이제는 모두 같은 속도로 둘씩 짝을 지어 약 1 m 간격으로 걷습니다.",
                "• Os grupos agora caminham realmente juntos. Antes, cada pessoa andava no seu próprio ritmo, então famílias e turistas ficavam muitas vezes a 3–5 m uns dos outros. Agora todos mantêm o mesmo ritmo e andam em pares, a cerca de 1 m.",
                "• Группы теперь действительно идут рядом. Раньше каждый шёл в своём темпе, поэтому семьи и туристы часто были в 3–5 м друг от друга. Теперь все держат один темп и идут парами, примерно в 1 м друг от друга.",
                "• 现在同组的人真正走在一起了。以前每个人都按自己的速度走，所以家人和游客之间常常相距 3–5 米。现在大家保持相同的速度，两人一排，相距约 1 米。");
            D(d, "Families go out together, parents take their kids to school and co-workers share a car.",
                "Familien gehen zusammen aus, Eltern bringen ihre Kinder zur Schule und Kollegen teilen sich ein Auto.",
                "Las familias salen juntas, los padres llevan a sus hijos al colegio y los compañeros de trabajo comparten coche.",
                "Les familles sortent ensemble, les parents emmènent leurs enfants à l'école et les collègues partagent une voiture.",
                "가족이 함께 외출하고, 부모가 아이를 학교에 데려다주며, 직장 동료가 차를 함께 탑니다.",
                "Famílias saem juntas, os pais levam os filhos à escola e colegas de trabalho dividem o carro.",
                "Семьи гуляют вместе, родители водят детей в школу, а коллеги ездят на одной машине.",
                "家人一起出门，父母送孩子上学，同事拼车上班。");
            D(d, "Families", "Familien", "Familias", "Familles", "가족", "Famílias", "Семьи", "家庭");
            D(d, "Commuting", "Arbeitsweg", "Trayectos al trabajo", "Trajets vers le travail", "출퇴근", "Trajeto para o trabalho", "Дорога на работу", "通勤");
            D(d, "Tourists", "Touristen", "Turistas", "Touristes", "관광객", "Turistas", "Туристы", "游客");
            D(d, "Families go out together", "Familien gehen zusammen aus", "Las familias salen juntas", "Les familles sortent ensemble", "가족이 함께 외출", "Famílias saem juntas", "Семьи гуляют вместе", "家人一起出门");
            D(d, "When someone goes to a shop or a park, their household goes along and they come back together.",
                "Wenn jemand in ein Geschäft oder einen Park geht, kommt der Haushalt mit und alle gehen zusammen zurück.",
                "Cuando alguien va a una tienda o a un parque, los de su casa van con él y vuelven juntos.",
                "Quand quelqu'un va dans un magasin ou un parc, les membres de son foyer l'accompagnent et ils rentrent ensemble.",
                "누군가 상점이나 공원에 가면 가족이 함께 가고 함께 돌아옵니다.",
                "Quando alguém vai a uma loja ou a um parque, quem mora com a pessoa vai junto e todos voltam juntos.",
                "Когда кто-то идёт в магазин или парк, домашние идут с ним и вместе возвращаются.",
                "有人去商店或公园时，家人会一起去，再一起回家。");
            D(d, "Chance that a family member comes along", "Chance, dass ein Familienmitglied mitkommt", "Probabilidad de que un familiar vaya también", "Chance qu'un membre de la famille vienne aussi", "가족 구성원이 함께 갈 확률", "Chance de alguém da família ir junto", "Шанс, что член семьи пойдёт вместе", "家人同行的概率");
            D(d, "Parents take kids to school", "Eltern bringen Kinder zur Schule", "Los padres llevan a los niños al colegio", "Les parents emmènent les enfants à l'école", "부모가 아이를 학교에 데려다줌", "Os pais levam os filhos à escola", "Родители водят детей в школу", "父母送孩子上学");
            D(d, "A parent walks the child to school or drops them off on the way to work. After school an adult comes to pick them up.",
                "Ein Elternteil bringt das Kind zu Fuß zur Schule oder setzt es auf dem Weg zur Arbeit ab. Nach der Schule holt ein Erwachsener es ab.",
                "Un padre o una madre acompaña al niño a pie al colegio o lo deja de camino al trabajo. Después de clase, un adulto va a recogerlo.",
                "Un parent accompagne l'enfant à pied à l'école ou le dépose en allant au travail. Après l'école, un adulte vient le chercher.",
                "부모가 아이를 걸어서 학교에 데려다주거나 출근길에 내려 줍니다. 학교가 끝나면 어른이 데리러 옵니다.",
                "O pai ou a mãe leva a criança a pé à escola ou a deixa no caminho do trabalho. Depois da aula, um adulto vai buscá-la.",
                "Родитель провожает ребёнка в школу пешком или высаживает по дороге на работу. После уроков его забирает взрослый.",
                "父母步行送孩子上学，或在上班途中顺路送到。放学后由大人来接。");
            D(d, "Small kids don't go out alone", "Kleine Kinder gehen nicht allein raus", "Los niños pequeños no salen solos", "Les jeunes enfants ne sortent pas seuls", "어린아이는 혼자 외출하지 않음", "Crianças pequenas não saem sozinhas", "Маленькие дети не ходят одни", "小孩不会独自出门");
            D(d, "They only go alone close to home and to school. Anywhere else an adult goes with them.",
                "Allein gehen sie nur in der Nähe des Zuhauses und zur Schule. Überall sonst geht ein Erwachsener mit.",
                "Solo van solos cerca de casa y al colegio. A cualquier otro sitio los acompaña un adulto.",
                "Ils ne vont seuls que près de chez eux et à l'école. Partout ailleurs, un adulte les accompagne.",
                "집 근처와 학교에만 혼자 갑니다. 다른 곳은 어른과 함께 갑니다.",
                "Só andam sozinhas perto de casa e até a escola. Para qualquer outro lugar, um adulto vai junto.",
                "Одни они ходят только рядом с домом и в школу. В другие места – только со взрослым.",
                "他们只会独自在家附近活动或去上学，去其他地方都有大人陪同。");
            D(d, "Share a car to work", "Fahrgemeinschaften zur Arbeit", "Compartir coche para ir al trabajo", "Covoiturage pour aller au travail", "출근길 카풀", "Carona para o trabalho", "Совместные поездки на работу", "拼车上班");
            D(d, "A driver picks up co-workers who live along the route and takes them back after work. Fewer cars on the road.",
                "Ein Fahrer nimmt Kollegen mit, die an seiner Strecke wohnen, und bringt sie nach der Arbeit zurück. Weniger Autos auf den Straßen.",
                "Un conductor recoge a compañeros de trabajo que viven en su ruta y los lleva de vuelta después. Menos coches en la carretera.",
                "Un conducteur prend des collègues qui habitent sur son trajet et les ramène après le travail. Moins de voitures sur les routes.",
                "운전자가 경로 근처에 사는 직장 동료를 태우고 퇴근 후 다시 데려다줍니다. 도로의 차가 줄어듭니다.",
                "O motorista pega colegas que moram no caminho e os leva de volta depois do trabalho. Menos carros nas ruas.",
                "Водитель подбирает коллег, которые живут по пути, и отвозит их обратно после работы. Меньше машин на дорогах.",
                "司机会接上住在沿途的同事，下班后再送他们回家。路上的车更少。");
            D(d, "Chance that someone agrees to share a ride", "Chance, dass jemand mitfährt", "Probabilidad de que alguien acepte compartir coche", "Chance que quelqu'un accepte le covoiturage", "카풀에 동의할 확률", "Chance de alguém aceitar a carona", "Шанс, что кто-то согласится ехать вместе", "同意拼车的概率");
            D(d, "Include people from buildings next door", "Auch Leute aus Nachbargebäuden", "Incluir a gente de los edificios de al lado", "Inclure les gens des bâtiments voisins", "옆 건물 사람도 포함", "Incluir pessoas dos prédios ao lado", "Также люди из соседних зданий", "包括隔壁建筑的人");
            D(d, "Also picks up people who work in a building next door.",
                "Nimmt auch Leute mit, die in einem Nachbargebäude arbeiten.",
                "También recoge a quienes trabajan en un edificio de al lado.",
                "Prend aussi les personnes qui travaillent dans un bâtiment voisin.",
                "옆 건물에서 일하는 사람도 태웁니다.",
                "Também pega quem trabalha em um prédio ao lado.",
                "Подбирает и тех, кто работает в соседнем здании.",
                "也会接上在隔壁建筑工作的人。");
            D(d, "Shopping on the way home", "Einkaufen auf dem Heimweg", "Compras de camino a casa", "Courses en rentrant du travail", "퇴근길 장보기", "Compras na volta para casa", "Покупки по дороге с работы", "下班顺路购物");
            D(d, "When the household is running low, someone coming back from work stops at a shop near home. Fewer separate trips.",
                "Wenn zu Hause die Vorräte knapp werden, geht jemand auf dem Heimweg von der Arbeit in ein Geschäft in der Nähe. Weniger Extrafahrten.",
                "Cuando en casa quedan pocas provisiones, quien vuelve del trabajo pasa por una tienda cercana. Menos viajes aparte.",
                "Quand les provisions baissent à la maison, la personne qui rentre du travail s'arrête dans un magasin proche. Moins de trajets séparés.",
                "집에 물건이 떨어져 가면 퇴근하는 사람이 집 근처 상점에 들릅니다. 따로 나가는 일이 줄어듭니다.",
                "Quando falta mercadoria em casa, quem volta do trabalho passa em uma loja perto de casa. Menos viagens separadas.",
                "Когда дома заканчиваются продукты, тот, кто едет с работы, заходит в магазин рядом с домом. Меньше отдельных поездок.",
                "家里物资不足时，下班回家的人会顺路去家附近的商店。减少单独出行。");
            D(d, "Tourists go sightseeing in groups", "Touristen erkunden die Stadt in Gruppen", "Los turistas visitan la ciudad en grupos", "Les touristes visitent en groupes", "관광객이 무리 지어 관광", "Turistas passeiam em grupos", "Туристы гуляют группами", "游客结伴观光");
            D(d, "Groups of 2 to 4 walk around together and leave the city together.",
                "Gruppen von 2 bis 4 Personen sind zusammen unterwegs und verlassen die Stadt zusammen.",
                "Grupos de 2 a 4 personas pasean juntos y se van juntos de la ciudad.",
                "Des groupes de 2 à 4 personnes se promènent ensemble et quittent la ville ensemble.",
                "2~4명이 함께 다니고 함께 도시를 떠납니다.",
                "Grupos de 2 a 4 pessoas passeiam juntos e saem juntos da cidade.",
                "Группы от 2 до 4 человек гуляют вместе и вместе уезжают из города.",
                "2 到 4 人一组同行，并一起离开城市。");
            D(d, "Chance that a tourist joins a group", "Chance, dass ein Tourist sich einer Gruppe anschließt", "Probabilidad de que un turista se una a un grupo", "Chance qu'un touriste rejoigne un groupe", "관광객이 무리에 합류할 확률", "Chance de um turista entrar em um grupo", "Шанс, что турист присоединится к группе", "游客加入小组的概率");
            D(d, "In the game everyone walks and drives alone, even small kids. With this mod families go out together, parents take their kids to school and pick them up, co-workers share a car and tourists go sightseeing in groups.",
                "Im Spiel geht und fährt jeder allein, sogar kleine Kinder. Mit dieser Mod gehen Familien zusammen aus, Eltern bringen ihre Kinder zur Schule und holen sie ab, Kollegen teilen sich ein Auto und Touristen sind in Gruppen unterwegs.",
                "En el juego todos caminan y conducen solos, incluso los niños pequeños. Con este mod las familias salen juntas, los padres llevan a sus hijos al colegio y los recogen, los compañeros de trabajo comparten coche y los turistas visitan la ciudad en grupos.",
                "Dans le jeu, chacun marche et conduit seul, même les jeunes enfants. Avec ce mod, les familles sortent ensemble, les parents emmènent leurs enfants à l'école et vont les chercher, les collègues partagent une voiture et les touristes visitent en groupes.",
                "게임에서는 어린아이까지 모두 혼자 걷고 운전합니다. 이 모드를 쓰면 가족이 함께 외출하고, 부모가 아이를 학교에 데려다주고 데려오며, 직장 동료가 차를 함께 타고, 관광객이 무리 지어 다닙니다.",
                "No jogo, todos andam e dirigem sozinhos, até crianças pequenas. Com este mod, famílias saem juntas, os pais levam e buscam os filhos na escola, colegas de trabalho dividem o carro e turistas passeiam em grupos.",
                "В игре все ходят и ездят поодиночке, даже маленькие дети. С этим модом семьи гуляют вместе, родители водят детей в школу и забирают их, коллеги ездят на одной машине, а туристы гуляют группами.",
                "在游戏中，每个人都独自走路和开车，连小孩也是。使用此模组后，家人一起出门，父母接送孩子上学，同事拼车上班，游客结伴观光。");
            D(d, "• Kids only go to school if your city has an elementary school.\n• Options → Better Together – turn each part on or off.",
                "• Kinder gehen nur zur Schule, wenn es in der Stadt eine Grundschule gibt.\n• Optionen → Better Together – jeden Teil ein- oder ausschalten.",
                "• Los niños solo van al colegio si la ciudad tiene una escuela primaria.\n• Opciones → Better Together: activar o desactivar cada parte.",
                "• Les enfants ne vont à l'école que si la ville a une école primaire.\n• Options → Better Together – activer ou désactiver chaque partie.",
                "• 도시에 초등학교가 있어야 아이들이 학교에 갑니다.\n• 옵션 → Better Together – 각 기능 켜기/끄기.",
                "• As crianças só vão à escola se a cidade tiver uma escola primária.\n• Opções → Better Together – ligar ou desligar cada parte.",
                "• Дети ходят в школу, только если в городе есть начальная школа.\n• Настройки → Better Together – включить или выключить каждую часть.",
                "• 城市里有小学，孩子才会去上学。\n• 选项 → Better Together – 可分别开启或关闭各项功能。");
            D(d, "now", "jetzt", "ahora", "maintenant", "현재", "agora", "сейчас", "当前");
            D(d, "total", "gesamt", "total", "total", "합계", "total", "всего", "总计");
            D(d, "show/hide", "ein-/ausblenden", "mostrar/ocultar", "afficher/masquer", "표시/숨기기", "mostrar/ocultar", "показать/скрыть", "显示/隐藏");
            D(d, "total = since the city was loaded", "gesamt = seit dem Laden der Stadt", "total = desde que se cargó la ciudad", "total = depuis le chargement de la ville", "합계 = 도시를 불러온 이후", "total = desde que a cidade foi carregada", "всего = с загрузки города", "总计 = 自载入城市以来");
            D(d, "Trips out together", "Gemeinsame Ausflüge", "Salidas juntos", "Sorties ensemble", "함께한 외출", "Saídas em família", "Совместные выходы", "一起出门");
            D(d, "Trips home together", "Gemeinsame Heimwege", "Vueltas a casa juntos", "Retours ensemble", "함께한 귀가", "Voltas para casa juntos", "Совместные возвращения", "一起回家");
            D(d, "Family members who came along", "Mitgekommene Familienmitglieder", "Familiares que fueron también", "Proches venus aussi", "함께 간 가족", "Familiares que foram junto", "Пошли вместе с семьёй", "同行的家人");
            D(d, "Kids and school", "Kinder und Schule", "Niños y colegio", "Enfants et école", "아이와 학교", "Crianças e escola", "Дети и школа", "孩子与学校");
            D(d, "Walked to school", "Zur Schule begleitet", "Acompañados al colegio", "Accompagnés à l'école", "학교에 데려다준 아이", "Levadas à escola", "Отведены в школу", "送到学校");
            D(d, "Driven to school", "Zur Schule gefahren", "Llevados al colegio en coche", "Déposés à l'école en voiture", "차로 등교한 아이", "Levadas à escola de carro", "Отвезены в школу на машине", "开车送到学校");
            D(d, "Adults going to pick up a kid", "Erwachsene, die ein Kind abholen", "Adultos que van a por un niño", "Adultes allant chercher un enfant", "아이를 데리러 가는 어른", "Adultos indo buscar uma criança", "Взрослые идут за ребёнком", "去接孩子的大人");
            D(d, "Picked up from school on foot", "Zu Fuß von der Schule abgeholt", "Recogidos del colegio a pie", "Ramenés de l'école à pied", "걸어서 하교시킨 아이", "Buscadas na escola a pé", "Забраны из школы пешком", "步行接回");
            D(d, "Picked up from school by car", "Mit dem Auto abgeholt", "Recogidos del colegio en coche", "Ramenés de l'école en voiture", "차로 하교시킨 아이", "Buscadas na escola de carro", "Забраны из школы на машине", "开车接回");
            D(d, "Kept from wandering off alone", "Nicht allein losgezogen", "No salieron solos", "Empêchés de partir seuls", "혼자 나가지 않은 아이", "Não saíram sozinhas", "Не ушли одни в город", "没有独自外出");
            D(d, "Going to work", "Weg zur Arbeit", "De camino al trabajo", "Aller au travail", "출퇴근길", "A caminho do trabalho", "Дорога на работу", "上下班");
            D(d, "Drivers who gave a ride", "Fahrer, die jemanden mitnahmen", "Conductores que llevaron a alguien", "Conducteurs ayant pris quelqu'un", "동승자를 태운 운전자", "Motoristas que deram carona", "Водители, взявшие попутчика", "搭载他人的司机");
            D(d, "People driven to work", "Zur Arbeit mitgenommen", "Llevados al trabajo", "Emmenés au travail", "차를 얻어 타고 출근", "Levados ao trabalho", "Подвезены на работу", "搭车上班");
            D(d, "People driven home from work", "Von der Arbeit heimgebracht", "Llevados a casa del trabajo", "Ramenés du travail", "차를 얻어 타고 퇴근", "Levados para casa do trabalho", "Подвезены с работы домой", "搭车回家");
            D(d, "Waiting by the road for a ride", "Warten an der Straße", "Esperan el coche en la calle", "Attendent une voiture", "길가에서 차를 기다림", "Esperando carona na rua", "Ждут машину у дороги", "在路边等车");
            D(d, "Group trips", "Gruppenausflüge", "Paseos en grupo", "Sorties en groupe", "단체 관광", "Passeios em grupo", "Групповые прогулки", "结伴游览");
            D(d, "Tourists who joined a group", "Touristen in Gruppen", "Turistas que se unieron a un grupo", "Touristes ayant rejoint un groupe", "무리에 합류한 관광객", "Turistas que entraram em um grupo", "Туристы, вошедшие в группу", "加入小组的游客");
            D(d, "Statistics", "Statistik", "Estadísticas", "Statistiques", "통계", "Estatísticas", "Статистика", "统计");
            D(d, "Show the statistics window (Alt+B)", "Statistikfenster anzeigen (Alt+B)", "Mostrar la ventana de estadísticas (Alt+B)", "Afficher la fenêtre de statistiques (Alt+B)", "통계 창 표시 (Alt+B)", "Mostrar a janela de estatísticas (Alt+B)", "Показать окно статистики (Alt+B)", "显示统计窗口 (Alt+B)");
            D(d, "How many people go out and ride together, how many kids are taken to school and picked up. The window opens in your city.", "Wie viele Leute zusammen unterwegs sind und wie viele Kinder zur Schule gebracht und abgeholt werden. Das Fenster öffnet sich in der Stadt.", "Cuántas personas salen y viajan juntas y a cuántos niños se lleva al colegio y se recoge. La ventana se abre en la ciudad.", "Combien de personnes sortent et roulent ensemble, combien d'enfants sont emmenés à l'école et ramenés. La fenêtre s'ouvre dans la ville.", "함께 외출하고 차를 타는 사람 수, 학교에 데려다주고 데려온 아이 수를 보여 줍니다. 창은 도시에서 열립니다.", "Quantas pessoas saem e andam de carro juntas, quantas crianças são levadas à escola e buscadas. A janela abre na cidade.", "Сколько людей гуляет и ездит вместе, сколько детей отвели в школу и забрали. Окно открывается в городе.", "显示有多少人一起出门和乘车，多少孩子被送去上学和接回。窗口在城市中打开。");
            D(d, "statistics window: who walks and rides together.", "Statistikfenster: wer zusammen geht und fährt.", "ventana de estadísticas: quién va y viaja junto.", "fenêtre de statistiques : qui marche et roule ensemble.", "통계 창: 누가 함께 걷고 타는지 보여 줍니다.", "janela de estatísticas: quem anda e viaja junto.", "окно статистики: кто ходит и ездит вместе.", "统计窗口：查看谁在结伴出行。");
            // Daily walks and "Show group".
            D(d, "Daily exercise", "Tägliche Bewegung", "Ejercicio diario", "Activité quotidienne", "일상 운동", "Exercício diário", "Ежедневная активность", "日常锻炼");
            D(d, "Morning exercise and evening walks", "Morgengymnastik und Abendspaziergänge", "Ejercicio por la mañana y paseos por la tarde", "Gymnastique le matin et promenades le soir", "아침 체조와 저녁 산책", "Ginástica de manhã e passeios à noite", "Утренняя зарядка и вечерние прогулки", "晨练和晚间散步");
            D(d, "In the morning some adults go to a nearby park to exercise, in the evening for a walk – in pairs or small groups. Times follow the game clock; with Real Time its daily schedule comes first.",
                "Morgens gehen einige Erwachsene zum Sport in einen nahen Park, abends spazieren – zu zweit oder in kleinen Gruppen. Die Zeiten richten sich nach der Spieluhr; mit Real Time hat dessen Tagesplan Vorrang.",
                "Por la mañana algunos adultos van a un parque cercano a hacer ejercicio y por la tarde a pasear, en parejas o grupos pequeños. Los horarios siguen el reloj del juego; con Real Time manda su horario diario.",
                "Le matin, certains adultes vont faire de la gymnastique dans un parc proche, le soir ils s'y promènent – à deux ou en petits groupes. Les horaires suivent l'horloge du jeu ; avec Real Time, son emploi du temps passe en premier.",
                "아침에는 일부 어른이 가까운 공원에서 운동하고, 저녁에는 산책합니다. 둘이서 또는 작은 무리로 갑니다. 시간은 게임 시계를 따르며, Real Time이 있으면 그 일과가 우선입니다.",
                "De manhã alguns adultos vão a um parque próximo se exercitar e à noite passear, em pares ou pequenos grupos. Os horários seguem o relógio do jogo; com o Real Time, a rotina dele vem primeiro.",
                "Утром часть взрослых идёт на зарядку в ближайший парк, вечером — на прогулку, парами или небольшими группами. Время по часам игры; с Real Time приоритет у его распорядка дня.",
                "早上部分成年人去附近的公园锻炼，晚上去散步，两人一起或结成小组。时间按游戏时钟；装有 Real Time 时以其日程为准。");
            D(d, "The “Show group” button in the window takes the camera to people walking or riding together and follows them.",
                "Die Schaltfläche „Gruppe zeigen“ im Fenster bringt die Kamera zu Leuten, die zusammen gehen oder fahren, und folgt ihnen.",
                "El botón «Mostrar grupo» de la ventana lleva la cámara a personas que van o viajan juntas y las sigue.",
                "Le bouton « Voir le groupe » de la fenêtre amène la caméra vers des personnes qui marchent ou roulent ensemble et les suit.",
                "창의 „무리 보기“ 버튼을 누르면 카메라가 함께 걷거나 타는 사람들에게 가서 따라갑니다.",
                "O botão “Mostrar grupo” na janela leva a câmera até pessoas que andam ou viajam juntas e as acompanha.",
                "Кнопка «Показать группу» в окне переносит камеру к людям, которые идут или едут вместе, и следует за ними.",
                "窗口中的“查看小组”按钮会把镜头移到一起步行或乘车的人身边并跟随他们。");
            D(d, "Morning exercise in the park", "Morgengymnastik im Park", "Ejercicio matutino en el parque", "Gymnastique matinale au parc", "공원에서 아침 체조", "Ginástica matinal no parque", "Утренняя зарядка в парке", "公园晨练");
            D(d, "Evening walks", "Abendspaziergänge", "Paseos por la tarde", "Promenades du soir", "저녁 산책", "Passeios à noite", "Вечерние прогулки", "晚间散步");
            D(d, "Evening walk", "Abendspaziergang", "Paseo por la tarde", "Promenade du soir", "저녁 산책", "Passeio à noite", "Вечерняя прогулка", "晚间散步");
            D(d, "Groups on the move", "Gruppen unterwegs", "Grupos en camino", "Groupes en route", "이동 중인 무리", "Grupos a caminho", "Группы в пути", "途中的小组");
            D(d, "Show group", "Gruppe zeigen", "Mostrar grupo", "Voir le groupe", "무리 보기", "Mostrar grupo", "Показать группу", "查看小组");
            D(d, "Next group", "Nächste Gruppe", "Siguiente grupo", "Groupe suivant", "다음 무리", "Próximo grupo", "Следующая группа", "下一个小组");
            D(d, "No group on the move right now. Try again in a moment.", "Gerade ist keine Gruppe unterwegs. Versuche es gleich noch einmal.", "Ahora no hay ningún grupo en camino. Inténtalo en un momento.", "Aucun groupe en route pour l'instant. Réessaie dans un moment.", "지금 이동 중인 무리가 없습니다. 잠시 후 다시 시도하세요.", "Nenhum grupo a caminho agora. Tente de novo daqui a pouco.", "Сейчас нет групп в пути. Попробуйте чуть позже.", "现在没有在途中的小组，请稍后再试。");
            D(d, "The camera follows a group and shows who is in it.", "Die Kamera folgt einer Gruppe und zeigt, wer dabei ist.", "La cámara sigue a un grupo y muestra quién va en él.", "La caméra suit un groupe et montre qui en fait partie.", "카메라가 무리를 따라가며 누가 함께 있는지 보여 줍니다.", "A câmera acompanha um grupo e mostra quem está nele.", "Камера следует за группой и показывает, кто в ней.", "镜头跟随一个小组并显示成员。");
            D(d, "people: {0}", "Personen: {0}", "personas: {0}", "personnes : {0}", "인원: {0}", "pessoas: {0}", "человек: {0}", "人数：{0}");
            D(d, "arrived", "angekommen", "han llegado", "arrivés", "도착함", "chegaram", "на месте", "已到达");
            D(d, "and {0} more", "und {0} weitere", "y {0} más", "et {0} de plus", "외 {0}명", "e mais {0}", "и ещё {0}", "还有 {0} 人");
            D(d, "Family out together", "Familie unterwegs", "Familia de paseo", "Famille de sortie", "함께 외출한 가족", "Família saindo junta", "Семья на прогулке", "全家一起出门");
            D(d, "Going home together", "Gemeinsam nach Hause", "Vuelven juntos a casa", "Rentrent ensemble", "함께 귀가", "Voltando juntos para casa", "Вместе домой", "一起回家");
            D(d, "Walking a kid to school", "Kind wird zur Schule gebracht", "Llevan a un niño al colegio", "Accompagne un enfant à l'école", "아이를 학교에 데려다줌", "Levando uma criança à escola", "Ведут ребёнка в школу", "送孩子上学");
            D(d, "Going to pick up a kid from school", "Holt ein Kind von der Schule ab", "Va a recoger a un niño al colegio", "Va chercher un enfant à l'école", "학교로 아이를 데리러 감", "Indo buscar uma criança na escola", "Идёт за ребёнком в школу", "去学校接孩子");
            D(d, "Tourists sightseeing together", "Touristen besichtigen gemeinsam", "Turistas de visita juntos", "Touristes en visite ensemble", "함께 관광하는 관광객", "Turistas passeando juntos", "Туристы осматривают город вместе", "游客结伴观光");
            D(d, "Shared ride", "Fahrgemeinschaft", "Viaje compartido", "Covoiturage", "함께 타기", "Carona", "Совместная поездка", "拼车");
            D(d, "leads", "führt", "guía", "en tête", "앞장섬", "lidera", "ведёт", "带头");
            D(d, "driver", "Fahrer", "conductor", "conducteur", "운전자", "motorista", "водитель", "司机");
            D(d, "waiting for the ride", "wartet aufs Auto", "espera el coche", "attend la voiture", "차를 기다림", "esperando a carona", "ждёт машину", "等车");
            D(d, "getting in", "steigt ein", "subiendo", "monte", "타는 중", "entrando", "садится", "正在上车");
            D(d, "in the car", "im Auto", "en el coche", "dans la voiture", "차 안", "no carro", "в машине", "在车上");
            D(d, "waiting at school", "wartet in der Schule", "espera en el colegio", "attend à l'école", "학교에서 기다림", "esperando na escola", "ждёт в школе", "在学校等待");
            D(d, "tourist", "Tourist", "turista", "touriste", "관광객", "turista", "турист", "游客");
            D(d, "child", "Kind", "niño", "enfant", "어린이", "criança", "ребёнок", "儿童");
            D(d, "teenager", "Jugendlicher", "adolescente", "adolescent", "청소년", "adolescente", "подросток", "青少年");
            D(d, "senior", "Senior", "mayor", "senior", "노인", "idoso", "пенсионер", "老人");
            D(d, "adult", "Erwachsener", "adulto", "adulte", "어른", "adulto", "взрослый", "成年人");
            // 1.0.4: group filter in the statistics window.
            D(d, "All groups", "Alle", "Todos", "Tous", "전체", "Todos", "Все", "全部");
            D(d, "Families out", "Familien", "Familias", "Familles", "가족 외출", "Famílias", "Семьи", "全家出门");
            D(d, "Going home", "Heimweg", "A casa", "Retours", "귀가", "Volta p/ casa", "Домой", "回家");
            D(d, "School drop-off", "Zur Schule", "Al colegio", "Vers l'école", "등교", "Ida à escola", "В школу", "送孩子上学");
            D(d, "School pickup", "Abholen", "Recogidas", "Sortie d'école", "하교 마중", "Buscar na escola", "Из школы", "接孩子");
            D(d, "Exercise", "Sport", "Ejercicio", "Gymnastique", "운동", "Exercício", "Зарядка", "锻炼");
            D(d, "Walks", "Spaziergänge", "Paseos", "Promenades", "산책", "Passeios", "Прогулки", "散步");
            D(d, "Car sharing", "Mitfahren", "Coche compartido", "Covoiturage", "함께 타기", "Carona", "Общая машина", "拼车");
            D(d, "No group of this kind right now. Try again in a moment.", "So eine Gruppe ist gerade nicht unterwegs. Versuche es gleich noch einmal.", "Ahora no hay ningún grupo de este tipo. Inténtalo en un momento.", "Aucun groupe de ce type pour l'instant. Réessaie dans un moment.", "지금은 이런 무리가 없습니다. 잠시 후 다시 시도하세요.", "Nenhum grupo desse tipo agora. Tente de novo daqui a pouco.", "Сейчас таких групп нет. Попробуйте чуть позже.", "现在没有这类小组，请稍后再试。");
            return d;
        }
    }
}
