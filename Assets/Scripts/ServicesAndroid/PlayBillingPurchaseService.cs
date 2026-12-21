#pragma warning disable CS0618
using System;
using System.Collections.Generic;
using Lullbreakers.Game;
using UnityEngine.Purchasing;
using UnityEngine.Purchasing.Extension;

namespace Lullbreakers.Services.Android
{
    /// <summary>Unity IAP sur Google Play Billing, paquets de cassettes consommables ; le crédit passe par <see cref="GameServices.Deliver"/>.</summary>
    public sealed class PlayBillingPurchaseService : Lullbreakers.Game.IPurchaseService, IDetailedStoreListener
    {
        private readonly List<CoinPack> _packs = CoinPacks.Defaults();
        private IStoreController _controller;
        private Action<bool> _ready;
        private Action<int, string> _pending;

        public bool IsReady => _controller != null;
        public IReadOnlyList<CoinPack> Packs => _packs;

        public void Initialize(Action<bool> done)
        {
            if (IsReady) { done?.Invoke(true); return; }
            _ready = done;
            var builder = ConfigurationBuilder.Instance(StandardPurchasingModule.Instance());
            foreach (var pack in _packs) builder.AddProduct(pack.Id, ProductType.Consumable);
            UnityPurchasing.Initialize(this, builder);
        }

        public void Buy(string productId, Action<int, string> done)
        {
            if (!IsReady) { done?.Invoke(0, "store not ready"); return; }
            if (_pending != null) { done?.Invoke(0, "a purchase is already running"); return; }
            _pending = done;
            _controller.InitiatePurchase(productId);
        }

        /// <summary>Google Play rend les achats non consommés au démarrage par ProcessPurchase : il n'y a rien d'autre à restaurer pour des consommables.</summary>
        public void Restore(Action<int, string> done) => done?.Invoke(0, null);

        public void OnInitialized(IStoreController controller, IExtensionProvider extensions)
        {
            _controller = controller;
            foreach (var pack in _packs)
            {
                var product = controller.products.WithID(pack.Id);
                if (product != null && product.metadata != null) Price(pack, product);
            }
            Finish(true);
        }

        public void OnInitializeFailed(InitializationFailureReason error) => Finish(false);

        public void OnInitializeFailed(InitializationFailureReason error, string message) => Finish(false);

        public PurchaseProcessingResult ProcessPurchase(PurchaseEventArgs args)
        {
            var pack = _packs.Find(p => p.Id == args.purchasedProduct.definition.id);
            var done = _pending;
            _pending = null;
            if (pack != null)
            {
                if (args.purchasedProduct.metadata != null) Price(pack, args.purchasedProduct);
                GameServices.TrackPackPurchase(pack.Id, pack.Amount, pack.Currency);
                GameServices.Deliver(pack.Coins);
            }
            done?.Invoke(pack?.Coins ?? 0, pack == null ? "unknown product" : null);
            return PurchaseProcessingResult.Complete;
        }

        private static void Price(CoinPack pack, Product product)
        {
            pack.Price = product.metadata.localizedPriceString;
            pack.Amount = (double)product.metadata.localizedPrice;
            pack.Currency = product.metadata.isoCurrencyCode ?? "";
        }

        public void OnPurchaseFailed(Product product, PurchaseFailureReason reason) => Fail(reason.ToString());

        public void OnPurchaseFailed(Product product, PurchaseFailureDescription description) => Fail(description.reason.ToString());

        private void Fail(string reason)
        {
            var done = _pending;
            _pending = null;
            done?.Invoke(0, reason);
        }

        private void Finish(bool ok)
        {
            var done = _ready;
            _ready = null;
            done?.Invoke(ok);
        }
    }
}
