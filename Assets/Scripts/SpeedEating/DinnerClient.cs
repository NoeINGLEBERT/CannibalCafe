using System;
using System.Linq;
using UnityEngine;

namespace CannibalCafe.SpeedEating
{
    internal sealed class DinnerClient
    {
        private readonly DinnerView view;
        private SeatUpdate state;
        private DatingProfile[] roster;
        private bool submitted, recorded;
        private readonly Action<int, bool> completed;
        private int assigned = -1;
        private string voice;
        public Stage Phase => state?.phase ?? Stage.Lobby;
        public ModelState Model => state?.model ?? ModelState.Ready;
        public int Version => state?.version ?? 0;

        public DinnerClient(DinnerView view, Action leave, Func<int, Intent, int, string, bool> send,
            Action<int, bool> completed = null)
        {
            this.view = view;
            this.completed = completed;
            view.Leave = () =>
            {
                if (Phase == Stage.Lobby || Phase == Stage.Victory) leave();
            };
            view.Ready = () =>
            {
                if (state != null && !submitted)
                    send(state.version, Intent.Ready, state.ready[state.seat] ? 0 : 1, null);
            };
            view.Send = text => Phase == Stage.Chat && Model == ModelState.Ready &&
                send(state.version, Intent.Message, 0, text);
            view.Typing = writing =>
            {
                if (Phase == Stage.Chat) send(state.version, Intent.Typing, writing ? 1 : 0, null);
            };
            view.Vote = value =>
            {
                if (Phase == Stage.Chat) send(state.version, Intent.Vote, value, null);
            };
            view.Order = target =>
            {
                if (Phase == Stage.Order && !submitted)
                    Submit(send, Intent.Order, target);
            };
            view.Continue = () =>
            {
                if (Phase == Stage.Check && !submitted)
                    Submit(send, Intent.Continue, 0);
            };
        }

        private void Submit(Func<int, Intent, int, string, bool> send, Intent intent, int value)
        {
            submitted = true;
            view.Waiting(intent == Intent.Order);
            // The master may immediately respond with the next phase.
            send(state.version, intent, value, null);
        }

        public void Reset()
        {
            state = null;
            submitted = false;
            roster = null;
            assigned = -1;
            voice = null;
            recorded = false;
            view.Hide();
        }

        // Validate guest snapshots before touching the scene, even for JSON that deserializes.
        public bool AcceptRemote(string json)
        {
            if (string.IsNullOrEmpty(json) || json.Length > 32768) return false;
            SeatUpdate update;
            try { update = JsonUtility.FromJson<SeatUpdate>(json); }
            catch (ArgumentException) { return false; }
            if (update == null || update.seat != 1 || update.ready?.Length != 2 ||
                (uint)update.model > (uint)ModelState.Retrying ||
                update.completed < 0 || update.completed > DinnerMatch.Population) return false;

            bool ValidId(int id) => id >= 0 && id < DinnerMatch.Population;
            if (update.phase == Stage.Reservation || (update.sync && update.phase != Stage.Lobby))
            {
                if (update.roster?.Length != DinnerMatch.Population) return false;
                for (int i = 0; i < update.roster.Length; i++)
                {
                    var p = update.roster[i];
                    if (p == null || p.index != i || p.answers?.Length != 3 || p.prompts?.Length != 3 ||
                        (p.meatKg != 0 && (p.meatKg < DatingProfile.MinKg || p.meatKg > DatingProfile.MaxKg)))
                        return false;
                }
            }
            bool hasProfiles = roster != null || update.sync;
            if (update.vote < -1 || update.vote > 1 || update.recent?.Length > 24 ||
                update.recent?.Any(n => n == null || string.IsNullOrWhiteSpace(n.text) || n.text.Length > 280) == true)
                return false;
            if (update.phase != Stage.Victory && update.opponent != -1) return false;
            switch (update.phase)
            {
                case Stage.Lobby:
                    if (update.profile != -1) return false;
                    break;
                case Stage.Reservation:
                    if (!ValidId(update.profile) || update.voice?.Length > 94) return false;
                    break;
                case Stage.Reveal:
                case Stage.Chat:
                    if (!hasProfiles || !ValidId(assigned) || !ValidId(update.profile) || update.profile == assigned) return false;
                    break;
                case Stage.Order:
                    if (!hasProfiles || update.choices == null || !update.choices.All(ValidId) ||
                        update.choices.Length > 5 || update.choices.Length == 0) return false;
                    break;
                case Stage.Check:
                    if (!hasProfiles || update.receipts?.Any(r => r?.victims == null || !r.victims.All(ValidId)) == true)
                        return false;
                    break;
                case Stage.Victory:
                    if (update.meatDelta < -DatingProfile.MaxKg ||
                        update.meatDelta > (DinnerMatch.Population - 1) * DatingProfile.MaxKg) return false;
                    if (!hasProfiles || !ValidId(assigned) || !ValidId(update.opponent) || assigned == update.opponent ||
                        (update.profile != -1 && update.profile != assigned && update.profile != update.opponent)) return false;
                    break;
                default: return false;
            }
            Accept(update);
            return true;
        }

        public void Accept(SeatUpdate update)
        {
            if (state != null && update.version < state.version) return;
            if (!update.sync && state != null && update.version == state.version &&
                Phase != Stage.Lobby && Phase != Stage.Reservation) return;
            // A resume snapshot may repeat the result. Settle the dinner just once.
            if (update.phase == Stage.Reservation)
            {
                assigned = update.profile;
                voice = update.voice;
            }
            if (update.phase == Stage.Victory && !recorded && assigned >= 0)
            {
                recorded = true;
                completed?.Invoke(update.meatDelta, update.profile == assigned);
            }
            state = update;
            submitted = state.waiting;
            if (Phase == Stage.Reservation || state.sync) roster = state.roster;
            DatingProfile profile = null;
            if (Phase == Stage.Reservation || Phase == Stage.Chat || Phase == Stage.Reveal) profile = roster[state.profile];
            switch (Phase)
            {
                case Stage.Lobby:
                case Stage.Reservation:
                    view.Lobby(state.completed, state.ready, state.seat, profile, state.voice);
                    break;
                case Stage.Reveal:
                case Stage.Chat:
                    view.Conversation(profile, roster[assigned], voice, Phase == Stage.Reveal);
                    if (Phase == Stage.Chat && state.sync) view.Restore(state.recent, state.vote);
                    if (state.model != ModelState.Ready)
                        view.Timer(Mathf.Max(0, state.remaining / 1000f), Phase == Stage.Reveal);
                    break;
                case Stage.Order:
                    if (submitted) view.Waiting(true);
                    else view.Orders(roster, state.choices, state.cooldown);
                    break;
                case Stage.Check:
                    if (submitted) view.Waiting(false);
                    else view.Check(roster, state.receipts ?? Array.Empty<Receipt>());
                    break;
                case Stage.Victory:
                    view.Victory(roster[assigned], roster[state.opponent], state.profile);
                    break;
            }
        }

        public void Tick(int now)
        {
            if (Model == ModelState.Ready && (Phase == Stage.Reveal || Phase == Stage.Chat))
                view.Timer(Mathf.Max(0, unchecked(state.deadline - now) / 1000f), Phase == Stage.Reveal);
        }

        public void Message(int version, string text, bool sent)
        {
            if (Phase == Stage.Chat && state.version == version)
                view.Message(text, sent);
        }

        public void Indicate(int version, bool writing)
        {
            if (Phase == Stage.Chat && state.version == version) view.Indicate(writing);
        }
    }
}
