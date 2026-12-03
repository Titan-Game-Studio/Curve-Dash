using System;
using System.Collections.Generic;
using UnityEngine;
using Zenject;

namespace STG.CurveDash
{
    /// <summary>
    /// Picking up a gem drop opens a pick-1-of-3 gem offer (the game pauses until the player chooses). The chosen gem
    /// is learned and socketed on its own by <see cref="SkillLoadoutService.Learn"/>: an active skill goes to the first
    /// empty slot, a support to the first slot whose skill it supports.
    /// <para>
    /// Offers favour gems the player does not know yet. Supports are only offered once an active skill is slotted and
    /// only if they support one of the slotted skills, so a support never ends up with nothing to link to.
    /// </para>
    /// </summary>
    public sealed class GemOfferService : IDisposable
    {
        public const int Choices = 3;

        public sealed class Offer
        {
            public readonly List<GemItemData> Gems = new List<GemItemData>();
        }

        public static GemOfferService Current { get; private set; }

        public event Action<Offer> OfferChanged;
        public event Action OfferClosed;

        readonly SkillLoadoutService _skills;
        readonly WaveSystem _waves;
        readonly Queue<GemItemData> _pending = new Queue<GemItemData>();

        public GemOfferService(SkillLoadoutService skills, [InjectOptional] WaveSystem waves = null)
        {
            _skills = skills;
            _waves = waves;
            Current = this;
            if (_waves != null) _waves.RunReset += Clear;
        }

        public Offer CurrentOffer { get; private set; }
        public int Queued => _pending.Count;

        public void Dispose()
        {
            if (Current == this) Current = null;
            if (_waves != null) _waves.RunReset -= Clear;
            GamePause.Release(this);
        }

        /// <summary>Opens an offer for a picked-up gem drop (queued while another gem offer is open).</summary>
        public void OfferFor(GemItemData dropped)
        {
            if (CurrentOffer != null) { _pending.Enqueue(dropped); return; }
            Open(dropped);
        }

        void Open(GemItemData dropped)
        {
            var offer = Roll(dropped);
            if (offer.Gems.Count == 0)
            {
                if (dropped != null) _skills.Learn(dropped); // nothing to choose from: keep the old behaviour
                return;
            }
            CurrentOffer = offer;
            GamePause.Request(this);
            OfferChanged?.Invoke(offer);
        }

        public bool Pick(int index)
        {
            var offer = CurrentOffer;
            if (offer == null || index < 0 || index >= offer.Gems.Count) return false;
            var gem = offer.Gems[index];
            CurrentOffer = null;
            GamePause.Release(this);
            OfferClosed?.Invoke();
            _skills.Learn(gem);
            if (_pending.Count > 0) Open(_pending.Dequeue());
            return true;
        }

        /// <summary>Drops the open offer and the queue (run reset).</summary>
        public void Clear()
        {
            _pending.Clear();
            if (CurrentOffer == null) return;
            CurrentOffer = null;
            GamePause.Release(this);
            OfferClosed?.Invoke();
        }

        // ------------------------------------------------------------------ rolling

        /// <summary>Whether <paramref name="gem"/> may be offered now (see the class summary).</summary>
        public bool CanOffer(GemItemData gem)
        {
            if (gem?.EmbeddedAbility == null) return false;
            if (!SkillLoadoutService.IsSupport(gem)) return true;
            return _skills.HasActiveSkill && _skills.FitsAnyOpenSlot(gem);
        }

        Offer Roll(GemItemData dropped)
        {
            var offer = new Offer();
            var fresh = new List<GemItemData>();
            var known = new List<GemItemData>();
            foreach (var g in _skills.AllGems())
            {
                if (!CanOffer(g)) continue;
                (_skills.IsKnown(g) ? known : fresh).Add(g);
            }

            // The dropped gem is one of the three when it is new and can be used.
            if (dropped != null && fresh.Contains(dropped))
            {
                offer.Gems.Add(dropped);
                fresh.Remove(dropped);
            }
            while (offer.Gems.Count < Choices && fresh.Count > 0) offer.Gems.Add(TakeWeighted(fresh));
            // Everything usable is known already: known gems turn into a Reroll Shard when taken.
            while (offer.Gems.Count < Choices && known.Count > 0)
            {
                int i = UnityEngine.Random.Range(0, known.Count);
                offer.Gems.Add(known[i]);
                known.RemoveAt(i);
            }
            return offer;
        }

        // Supports that can be socketed right away count double, so the offer helps the current build.
        GemItemData TakeWeighted(List<GemItemData> pool)
        {
            float total = 0f;
            foreach (var g in pool) total += Weight(g);
            float r = UnityEngine.Random.value * total;
            for (int i = 0; i < pool.Count; i++)
            {
                r -= Weight(pool[i]);
                if (r > 0f && i < pool.Count - 1) continue;
                var pick = pool[i];
                pool.RemoveAt(i);
                return pick;
            }
            return null;
        }

        float Weight(GemItemData gem)
        {
            if (!SkillLoadoutService.IsSupport(gem)) return 1f;
            return _skills.FitsAnyOpenSlot(gem, needRoom: true) ? 2f : 1f;
        }
    }
}
