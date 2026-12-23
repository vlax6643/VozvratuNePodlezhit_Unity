using System.Collections.Generic;
using System.Linq;
using Polka.Dialogue;
using Polka.Model;
using Polka.Rules;
using Polka.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace Polka.UI
{
    /// <summary>
    /// Подача диалогов. Обычная реплика — облако у головы клиента: исчезает само и ничего не блокирует.
    /// Выбор ответа — «наезд»: клиент крупно, всё вокруг размыто, время смены стоит, пока игрок не ответит.
    /// </summary>
    public sealed partial class ShiftScreen
    {
        private const float TypeSpeed = 45f;      // символов в секунду
        private const int FocusAnimMs = 280;      // как transition-duration у .talk в shift.uss

        private VisualElement _talk, _talkPortrait, _talkOptions, _topbar;
        private Label _talkSpeaker, _talkText, _talkHint;
        private bool _talkOn;
        private YarnOptions _talkShown;           // набор ответов, который сейчас на экране
        private string _talkFull = "";
        private float _talkChars;

        /// <summary>Вопрос, на который клиент ждёт ответа: остаётся на экране вместе с вариантами.</summary>
        private readonly Dictionary<CaseState, YarnLine> _question = new Dictionary<CaseState, YarnLine>();
        private YarnLine _timedLine;
        private float _lineLeft;

        private void BuildTalk()
        {
            _topbar = Root.Q("topbar");
            _talk = Ui.El("talk hidden");
            _talkPortrait = Ui.El("talk__portrait");
            _talkPortrait.pickingMode = PickingMode.Ignore;
            _talk.Add(_talkPortrait);
            var cloud = Ui.El("talk__cloud");
            cloud.Add(Ui.El("bubble__tail talk__tail"));
            cloud.Add(_talkSpeaker = Ui.Text("", "talk__speaker"));
            cloud.Add(_talkText = Ui.Text("", "talk__text"));
            cloud.Add(_talkOptions = Ui.El("talk__options"));
            cloud.Add(_talkHint = Ui.Text("", "caption talk__hint"));
            _talk.Add(cloud);
            _notice.parent.Insert(_notice.parent.IndexOf(_notice), _talk); // под уведомлениями и справочником
        }

        /// <summary>Клиент у стойки ждёт обязательного ответа.</summary>
        private bool NeedsAnswer =>
            _sim != null && !_sim.Ended && _sim.Active != null && _sim.Location == PlayerLocation.Counter && !_sim.InFitting(_sim.Active)
            && _runners.TryGetValue(_sim.Active, out var r) && r.CurrentOptions != null;

        private void ResetTalk()
        {
            _question.Clear();
            _timedLine = null;
            _talkShown = null;
            _talkOn = false;
            _talk.RemoveFromClassList("talk--in");
            Ui.Show(_talk, false);
            SetBackdropBlur(false);
            _portrait.style.opacity = StyleKeyword.Null;
        }

        private void TickDialogue(float dt)
        {
            // реплика без выбора держится столько, сколько нужно на чтение, и уходит сама
            var line = _sim.Active != null && _runners.TryGetValue(_sim.Active, out var r) ? r.CurrentLine : null;
            if (line != _timedLine)
            {
                _timedLine = line;
                _lineLeft = line == null ? 0 : Mathf.Clamp(1.4f + line.Text.Length * 0.06f, 2.4f, 7f);
            }
            if (line != null && !OverlayOpen)
            {
                _lineLeft -= dt;
                if (_lineLeft <= 0) AdvanceDialogue();
            }

            RefreshTalk();
            if (_talkOn && _talkChars < _talkFull.Length)
            {
                _talkChars += dt * TypeSpeed;
                ShowTyped();
            }
        }

        /// <summary>Досказать всё, что клиент говорит без вопроса: решение не ждёт конца реплики.</summary>
        private void FinishLines(CaseState cs)
        {
            while (_runners.TryGetValue(cs, out var r) && r.CurrentLine != null)
            {
                r.Advance();
                AfterRunnerStep(cs, r);
            }
        }

        private void RefreshTalk()
        {
            bool need = NeedsAnswer;
            if (need)
            {
                var cs = _sim.Active;
                var opts = _runners[cs].CurrentOptions;
                if (opts != _talkShown) FillTalk(cs, opts);
            }
            if (need == _talkOn) return;
            _talkOn = need;
            if (need) OpenTalk(); else CloseTalk();
        }

        private void FillTalk(CaseState cs, YarnOptions opts)
        {
            _talkShown = opts;
            _question.TryGetValue(cs, out var q);
            _talkSpeaker.text = q?.Speaker ?? cs.Client.Name;
            _talkFull = q?.Text ?? "";
            _talkChars = 0;
            ShowTyped();
            _talkOptions.Clear();
            for (int i = 0; i < opts.Options.Count; i++)
            {
                int idx = i;
                _talkOptions.Add(Ui.Btn($"{i + 1}.  {opts.Options[i].Text}", "btn talk__option", () => ChooseOption(idx)));
            }
            _talkHint.text = $"Время остановлено · ответьте кликом или клавишей 1–{opts.Options.Count}";
            _emotion.TryGetValue(cs, out var emo);
            Art.Apply(_talkPortrait, Art.Portrait(cs.Client.Id, emo ?? "neutral"), cs.Client.Name);
        }

        /// <summary>Невидимый хвост текста остаётся в разметке, чтобы облако не росло по мере печати.</summary>
        private void ShowTyped()
        {
            int n = Mathf.Min(_talkFull.Length, Mathf.FloorToInt(_talkChars));
            _talkText.text = n >= _talkFull.Length ? _talkFull : _talkFull.Substring(0, n) + "<alpha=#00>" + _talkFull.Substring(n);
        }

        private void OpenTalk()
        {
            SetMode(ToolMode.None);
            // копия портрета встаёт ровно на место настоящего и оттуда «подъезжает»
            var from = _talk.parent.WorldToLocal(_portrait.worldBound);
            if (from.width > 1)
            {
                _talkPortrait.style.left = from.x; _talkPortrait.style.top = from.y;
                _talkPortrait.style.width = from.width; _talkPortrait.style.height = from.height;
            }
            Ui.Show(_talk, true);
            _portrait.style.opacity = 0;
            _talk.schedule.Execute(() =>
            {
                if (!_talkOn) return;
                _talk.AddToClassList("talk--in");
                SetBackdropBlur(true);
            }).StartingIn(20);
        }

        private void CloseTalk()
        {
            _talkShown = null;
            _talk.RemoveFromClassList("talk--in");
            SetBackdropBlur(false);
            _talk.schedule.Execute(() =>
            {
                if (_talkOn) return;
                Ui.Show(_talk, false);
                _portrait.style.opacity = StyleKeyword.Null;
            }).StartingIn(FocusAnimMs);
        }

        private void SetBackdropBlur(bool on)
        {
            _counter.EnableInClassList("backdrop--blur", on);
            _topbar.EnableInClassList("backdrop--blur", on);
        }
    }
}
