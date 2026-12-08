using System;
using PrimeGames.SDK.Common;

namespace PrimeGames.SDK.Viverse {
    [UnityEngine.Scripting.Preserve]
    public sealed class ViversePayments : CommonPayments {
        [UnityEngine.Scripting.Preserve]
        public ViversePayments(IData data) : base(data) { SetInitialized(); }
        protected override ProductData GetProductDataImpl(string tag) => DefaultProduct;
        protected override bool IsAlreadyPurchasedImpl(string tag) => false;
        protected override void PurchaseImpl(string tag, Action success, Action error = null) { error?.Invoke(); }
        protected override void RestorePurchasesImpl(Action<IRestoreData> callback) { callback?.Invoke(new RestoreData(this, Array.Empty<string>())); }
    }
}
