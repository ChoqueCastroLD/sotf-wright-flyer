using UnityEngine.Localization.Settings;

namespace WrightFlyer;

// Every word the mod shows, in the player's own game language (English when the game's language is not here).
static class Lang
{
    public const int Title = 0, Fly = 1, RideAlong = 2, GetOff = 3, TakeControls = 4, AddBattery = 5, NoBattery = 6, BiggerBox = 7,
        SecondMotor = 8, FitWheels = 9, Repair = 10, Throttle = 11, Pitch = 12, Bank = 13, JumpOut = 14, View = 15;

    static readonly Dictionary<string, string[]> Packs = new()
    {
        ["en"] = new[] { "Wright Flyer", "Fly", "Ride along", "Get off", "Take the controls", "Add a battery", "no battery", "Bigger battery box", "Second motor", "Fit wheels", "Repair", "Throttle / brake", "Nose down / up", "Bank", "Jump out", "Change view" },
        ["es"] = new[] { "Wright Flyer", "Pilotar", "Ir de pasajero", "Bajar", "Tomar los mandos", "Poner una batería", "sin baterías", "Caja de baterías más grande", "Segundo motor", "Poner ruedas", "Reparar", "Acelerador / freno", "Morro abajo / arriba", "Inclinar", "Saltar", "Cambiar vista" },
        ["de"] = new[] { "Wright Flyer", "Fliegen", "Mitfliegen", "Absteigen", "Steuer übernehmen", "Batterie einsetzen", "keine Batterie", "Größerer Batteriekasten", "Zweiter Motor", "Räder anbauen", "Reparieren", "Gas / Bremse", "Nase runter / hoch", "Schräglage", "Abspringen", "Ansicht wechseln" },
        ["fr"] = new[] { "Wright Flyer", "Piloter", "Monter en passager", "Descendre", "Prendre les commandes", "Ajouter une batterie", "pas de batterie", "Bac à batteries plus grand", "Second moteur", "Monter des roues", "Réparer", "Gaz / frein", "Piquer / cabrer", "Incliner", "Sauter", "Changer de vue" },
        ["it"] = new[] { "Wright Flyer", "Pilota", "Sali come passeggero", "Scendi", "Prendi i comandi", "Aggiungi una batteria", "niente batterie", "Vano batterie più grande", "Secondo motore", "Monta le ruote", "Ripara", "Manetta / freno", "Muso giù / su", "Inclina", "Salta giù", "Cambia visuale" },
        ["pt"] = new[] { "Wright Flyer", "Pilotar", "Ir de passageiro", "Descer", "Assumir os comandos", "Colocar uma bateria", "sem bateria", "Caixa de baterias maior", "Segundo motor", "Pôr rodas", "Reparar", "Acelerador / travão", "Nariz baixo / cima", "Inclinar", "Saltar", "Mudar a vista" },
        ["ru"] = new[] { "Флайер Райтов", "Пилотировать", "Сесть пассажиром", "Сойти", "Взять управление", "Вставить батарею", "нет батарей", "Большой отсек батарей", "Второй мотор", "Поставить колёса", "Починить", "Газ / тормоз", "Нос вниз / вверх", "Крен", "Выпрыгнуть", "Сменить вид" },
        ["pl"] = new[] { "Wright Flyer", "Pilotuj", "Leć jako pasażer", "Zejdź", "Przejmij stery", "Włóż baterię", "brak baterii", "Większa skrzynka na baterie", "Drugi silnik", "Załóż koła", "Napraw", "Przepustnica / hamulec", "Nos w dół / w górę", "Przechył", "Wyskocz", "Zmień widok" },
        ["ja"] = new[] { "ライトフライヤー", "操縦する", "同乗する", "降りる", "操縦を代わる", "バッテリーを入れる", "バッテリーなし", "大きなバッテリー箱", "2基目のモーター", "車輪を付ける", "修理する", "スロットル / ブレーキ", "機首 下げ / 上げ", "バンク", "飛び降りる", "視点切替" },
        ["ko"] = new[] { "라이트 플라이어", "조종하기", "동승하기", "내리기", "조종 넘겨받기", "배터리 넣기", "배터리 없음", "더 큰 배터리함", "두 번째 모터", "바퀴 달기", "수리", "스로틀 / 브레이크", "기수 내림 / 올림", "기울이기", "뛰어내리기", "시점 변경" },
        ["zh"] = new[] { "莱特飞行者", "驾驶", "搭乘", "下来", "接手操纵", "装入电池", "没有电池", "更大的电池箱", "第二台电机", "装上轮子", "修理", "油门 / 刹车", "机头 下 / 上", "倾斜", "跳下", "切换视角" },
        ["zh-Hant"] = new[] { "萊特飛行者", "駕駛", "搭乘", "下來", "接手操縱", "裝入電池", "沒有電池", "更大的電池箱", "第二台馬達", "裝上輪子", "修理", "油門 / 煞車", "機頭 下 / 上", "傾斜", "跳下", "切換視角" },
        ["tr"] = new[] { "Wright Flyer", "Uç", "Yolcu ol", "İn", "Kumandayı al", "Pil tak", "pil yok", "Daha büyük pil kutusu", "İkinci motor", "Tekerlek tak", "Onar", "Gaz / fren", "Burun aşağı / yukarı", "Yatış", "Atla", "Görünümü değiştir" },
        ["cs"] = new[] { "Wright Flyer", "Pilotovat", "Letět jako pasažér", "Vystoupit", "Převzít řízení", "Vložit baterii", "žádná baterie", "Větší box na baterie", "Druhý motor", "Nasadit kola", "Opravit", "Plyn / brzda", "Nos dolů / nahoru", "Náklon", "Vyskočit", "Změnit pohled" },
        ["sv"] = new[] { "Wright Flyer", "Flyg", "Åk med", "Kliv av", "Ta över spakarna", "Sätt i ett batteri", "inget batteri", "Större batterilåda", "Andra motorn", "Sätt på hjul", "Laga", "Gas / broms", "Nosen ner / upp", "Kränga", "Hoppa ut", "Byt vy" },
        ["fi"] = new[] { "Wright Flyer", "Lennä", "Matkusta mukana", "Astu pois", "Ota ohjaimet", "Lisää akku", "ei akkua", "Isompi akkulaatikko", "Toinen moottori", "Asenna pyörät", "Korjaa", "Kaasu / jarru", "Nokka alas / ylös", "Kallistus", "Hyppää", "Vaihda näkymää" },
    };

    static string[] _cached;
    static string _cachedCode;

    public static string[] Current
    {
        get
        {
            string code;
            try { code = LocalizationSettings.SelectedLocale?.Identifier.Code ?? "en"; }
            catch { code = "en"; }
            if (code == _cachedCode && _cached != null) return _cached;
            _cachedCode = code;
            var key = code.StartsWith("zh") && (code.Contains("Hant") || code.EndsWith("TW") || code.EndsWith("HK")) ? "zh-Hant" : code.Split('-')[0];
            return _cached = Packs.TryGetValue(code, out var p) || Packs.TryGetValue(key, out p) ? p : Packs["en"];
        }
    }

    public static string T(int i)
    {
        var p = Current;
        return i < p.Length ? p[i] : Packs["en"][i];
    }
}
