using System;
using UnityEngine.UIElements;

namespace SpaceTrader.Game
{
    /// <summary>
    /// Движение интерфейса: раскрытие панелей кинескопом и пульс тревоги.
    ///
    /// Живёт в Game/, а не в Sim/: симуляция физически не может обратиться
    /// к Unity, и это гарантирует asmdef, а не дисциплина.
    ///
    /// Всё здесь построено на переключении классов из Theme.uss, потому что
    /// @keyframes в USS нет. Длительность фазы лежит у класса, в который
    /// переходим: переход считается от целевого состояния.
    ///
    /// Правило, которое нельзя нарушать: анимация НЕ гейтит симуляцию.
    /// Часы гейтятся только паузой и длинным эпизодом. Ни одна строчка ниже
    /// не трогает GameState.
    /// </summary>
    public static class UiFx
    {
        /// <summary>Настройка «быстрый интерфейс»: панели появляются мгновенно.</summary>
        public static bool Instant;

        // 34 + 92 + 154 = 280 мс на раскрытие.
        const long PointMs = 34;
        const long LineMs = 92;
        const long FullMs = 154;

        // 90 + 66 = 156 мс на схлопывание плюс кадр на скрытие.
        // Закрывать всегда быстрее, иначе интерфейс ощущается вязким.
        const long LineOutMs = 90;
        const long PointOutMs = 66;

        const string Point = "crt--point";
        const string Line = "crt--line";
        const string Full = "crt--full";
        const string LineOut = "crt--line-out";
        const string PointOut = "crt--point-out";
        const string FlashOn = "crt__flash--on";
        const string BloomOn = "crt__bloom--on";
        const string BodyHidden = "crt__body--hidden";

        /// <summary>
        /// Раскрывает панель из точки: точка → полоса → развёртка.
        /// Ждёт внутри панели элементы с классами crt__flash и crt__body,
        /// блик crt__bloom может лежать рядом с панелью (он шире её).
        /// </summary>
        public static void OpenPanel(VisualElement panel, VisualElement bloom = null, Action onDone = null)
        {
            if (panel == null) return;

            var flash = panel.Q(className: "crt__flash");
            var body = panel.Q(className: "crt__body");

            ClearPhases(panel);
            panel.style.display = DisplayStyle.Flex;

            if (Instant)
            {
                panel.AddToClassList(Full);
                body?.RemoveFromClassList(BodyHidden);
                flash?.RemoveFromClassList(FlashOn);
                bloom?.RemoveFromClassList(BloomOn);
                onDone?.Invoke();
                return;
            }

            // Фаза 0: точка. Содержимого нет, есть только свет.
            panel.AddToClassList(Point);
            body?.AddToClassList(BodyHidden);
            flash?.AddToClassList(FlashOn);

            // Фаза 1: раскрытие по горизонтали. Здесь же блик шире панели.
            panel.schedule.Execute(() =>
            {
                panel.RemoveFromClassList(Point);
                panel.AddToClassList(Line);
                bloom?.AddToClassList(BloomOn);
            }).StartingIn(PointMs);

            // Фаза 2: развёртка по вертикали, заливка гаснет, текст проявляется.
            panel.schedule.Execute(() =>
            {
                panel.RemoveFromClassList(Line);
                panel.AddToClassList(Full);
                flash?.RemoveFromClassList(FlashOn);
                bloom?.RemoveFromClassList(BloomOn);
                body?.RemoveFromClassList(BodyHidden);
            }).StartingIn(PointMs + LineMs);

            if (onDone != null)
                panel.schedule.Execute(() => onDone()).StartingIn(PointMs + LineMs + FullMs);
        }

        /// <summary>Схлопывает панель обратно в точку и прячет её.</summary>
        public static void ClosePanel(VisualElement panel, VisualElement bloom = null, Action onDone = null)
        {
            if (panel == null) return;

            var flash = panel.Q(className: "crt__flash");
            var body = panel.Q(className: "crt__body");

            ClearPhases(panel);

            if (Instant)
            {
                panel.style.display = DisplayStyle.None;
                onDone?.Invoke();
                return;
            }

            panel.AddToClassList(Full);

            panel.schedule.Execute(() =>
            {
                panel.RemoveFromClassList(Full);
                panel.AddToClassList(LineOut);
                body?.AddToClassList(BodyHidden);
                flash?.AddToClassList(FlashOn);
                bloom?.AddToClassList(BloomOn);
            }).StartingIn(1);

            panel.schedule.Execute(() =>
            {
                panel.RemoveFromClassList(LineOut);
                panel.AddToClassList(PointOut);
                bloom?.RemoveFromClassList(BloomOn);
            }).StartingIn(1 + LineOutMs);

            panel.schedule.Execute(() =>
            {
                panel.style.display = DisplayStyle.None;
                flash?.RemoveFromClassList(FlashOn);
                onDone?.Invoke();
            }).StartingIn(1 + LineOutMs + PointOutMs);
        }

        static void ClearPhases(VisualElement panel)
        {
            panel.RemoveFromClassList(Point);
            panel.RemoveFromClassList(Line);
            panel.RemoveFromClassList(Full);
            panel.RemoveFromClassList(LineOut);
            panel.RemoveFromClassList(PointOut);
        }

        // ===================================================================
        // Тревога
        // ===================================================================

        public enum Alarm
        {
            None,
            /// <summary>Пират решил напасть и идёт к вам. Тонкая кромка, пульс 1,4 с.</summary>
            Approach,
            /// <summary>Стреляют. Толще, пульс 0,7 с.</summary>
            Fight
        }

        /// <summary>
        /// Включает или гасит красную кромку. Возвращает задание пульса,
        /// которое надо остановить при смене уровня: @keyframes в USS нет,
        /// поэтому пульс — это переключение opacity по расписанию, а плавность
        /// даёт transition на .vignette.
        /// </summary>
        public static IVisualElementScheduledItem SetAlarm(VisualElement vignette, Alarm level)
        {
            if (vignette == null) return null;

            vignette.RemoveFromClassList("vignette--near");
            vignette.RemoveFromClassList("vignette--fight");

            if (level == Alarm.None)
            {
                vignette.style.opacity = 0f;
                return null;
            }

            bool fight = level == Alarm.Fight;
            vignette.AddToClassList(fight ? "vignette--fight" : "vignette--near");

            float high = fight ? 0.90f : 0.55f;
            float low = fight ? 0.45f : 0.25f;
            long half = fight ? 350L : 700L;

            bool bright = true;
            return vignette.schedule.Execute(() =>
            {
                bright = !bright;
                vignette.style.opacity = bright ? high : low;
            }).Every(half);
        }

        /// <summary>
        /// Подсвечивает ту сторону кромки, откуда идёт угроза: направление
        /// считывается периферийным зрением раньше, чем игрок найдёт метку.
        /// bearing — угол на цель в градусах, 0 вправо, против часовой.
        /// </summary>
        public static void SetAlarmBearing(VisualElement vignette, float bearingDeg)
        {
            if (vignette == null) return;

            float rad = bearingDeg * UnityEngine.Mathf.Deg2Rad;
            float cos = UnityEngine.Mathf.Cos(rad);
            float sin = UnityEngine.Mathf.Sin(rad);

            Edge(vignette, "edge-right", cos);
            Edge(vignette, "edge-left", -cos);
            Edge(vignette, "edge-top", sin);
            Edge(vignette, "edge-bottom", -sin);
        }

        static void Edge(VisualElement vignette, string name, float weight)
        {
            var edge = vignette.Q(name);
            if (edge == null) return;
            // Только та половина, что смотрит на цель; в квадрате, чтобы
            // соседние стороны не светились вместе почти одинаково.
            float w = UnityEngine.Mathf.Clamp01(weight);
            edge.style.opacity = w * w;
        }
    }
}
