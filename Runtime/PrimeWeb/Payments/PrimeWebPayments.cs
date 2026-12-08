using AOT;
using PrimeGames.SDK.Common;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using UnityEngine;
using Logger = PrimeGames.SDK.Common.Logger;

namespace PrimeGames.SDK.PrimeWeb {

    [Provider(typeof(IPayments))]
    public class PrimeWebPayments : CommonPayments {

        [DllImport(Naming.InternalDll)] private static extern float primeSDK_payments_getProductPrice(string productTag);
        [DllImport(Naming.InternalDll)] private static extern string primeSDK_payments_getProductCurrency(string productTag);
        [DllImport(Naming.InternalDll)] private static extern bool primeSDK_payments_isProductPurchased(string productTag);
        [DllImport(Naming.InternalDll)] private static extern void primeSDK_payments_purchase(int senderId, string productTag, DelegateVoid onSuccess, DelegateVoid onError);
        [DllImport(Naming.InternalDll)] private static extern void primeSDK_payments_updatePurchases(int senderId, DelegateString onSuccess);

        [DllImport(Naming.InternalDll)] private static extern bool primeSDK_payments_usesTransactions();
        [DllImport(Naming.InternalDll)] private static extern void primeSDK_payments_purchaseTransaction(int senderId, string productTag, DelegateString onSuccess, DelegateString onError);
        [DllImport(Naming.InternalDll)] private static extern void primeSDK_payments_setWarningVisible(bool visible);
        [DllImport(Naming.InternalDll)] private static extern void primeSDK_payments_confirmTransaction(string orderId);
        [DllImport(Naming.InternalDll)] private static extern bool primeSDK_payments_claimTransaction(string orderId);
        [DllImport(Naming.InternalDll)] private static extern void primeSDK_payments_releaseTransaction(string orderId);
        [DllImport(Naming.InternalDll)] private static extern void primeSDK_payments_getTransactions(int senderId, DelegateString onSuccess);
        private static int nextCallbackId;

        [MonoPInvokeCallback(typeof(DelegateString))]
        private static void OnTransactionPurchaseError(int senderId, string code) {
            try {
                if (code == "MSN_IAP_ACCOUNT_NOT_SUPPORTED" && purchaseCallbacks.TryGetValue(senderId, out PurchaseInfo info))
                    info.onAccountWarning?.Invoke();
            }
            catch (Exception error) { Logger.CreateError(nameof(PrimeWebPayments), "MSN payment warning", error); }
            finally { OnPurchaseError(senderId); }
        }

        [MonoPInvokeCallback(typeof(DelegateString))]
        private static void OnTransactionPurchased(int senderId, string orderId) {
            if (!purchaseCallbacks.TryGetValue(senderId, out PurchaseInfo info)) return;
            purchaseCallbacks.Remove(senderId);
            if (!primeSDK_payments_claimTransaction(orderId)) { info.onError?.Invoke(); return; }
            try {
                info.onSuccess?.Invoke();
                primeSDK_payments_confirmTransaction(orderId);
            }
            catch (Exception exception) {
                primeSDK_payments_releaseTransaction(orderId);
                Logger.CreateError(nameof(PrimeWebPayments), "MSN grant failed; transaction remains pending", exception);
                info.onError?.Invoke();
            }
        }

        [MonoPInvokeCallback(typeof(DelegateString))]
        private static void OnTransactionsRestored(int senderId, string json) {
            if (!getPurchasesCallbacks.TryGetValue(senderId, out var info)) return;
            getPurchasesCallbacks.Remove(senderId);
            try {
                TransactionArray array = JsonUtility.FromJson<TransactionArray>(json);
                info.onTransactionData?.Invoke(array.Transactions ?? Array.Empty<Transaction>(), array.Purchases ?? Array.Empty<string>());
            }
            catch (Exception exception) { Logger.CreateError(nameof(PrimeWebPayments), "MSN restore failed", exception); }
        }

        [Serializable] private class TransactionArray { public Transaction[] Transactions; public string[] Purchases; }
        [Serializable] private class Transaction { public string orderId; public string productTag; public string[] productAliases; public bool isConsumable; }

        private sealed class TransactionRestoreData : IRestoreData {
            private readonly PrimeWebPayments payments;
            private readonly Transaction[] transactions;
            private readonly HashSet<string> restored = new();
            public string[] AllPurchases { get; }
            public string[] PendingProducts => transactions.Where(item => !restored.Contains(item.orderId)).SelectMany(item => item.productAliases ?? new[] { item.productTag }).Distinct().ToArray();
            public TransactionRestoreData(PrimeWebPayments payments, Transaction[] transactions, string[] purchases) {
                this.payments = payments;
                this.transactions = transactions;
                AllPurchases = purchases;
            }
            public void RestoreProduct(string productTag, Action onProductRestore) {
                if (onProductRestore == null) return;
                foreach (Transaction item in transactions.Where(item => (item.productTag == productTag || item.productAliases?.Contains(productTag) == true) && !restored.Contains(item.orderId))) {
                    if (!primeSDK_payments_claimTransaction(item.orderId)) { restored.Add(item.orderId); continue; }
                    try {
                        payments.SupplyProduct(productTag, onProductRestore, true);
                        restored.Add(item.orderId);
                        primeSDK_payments_confirmTransaction(item.orderId);
                    }
                    catch { primeSDK_payments_releaseTransaction(item.orderId); throw; }
                }
            }
        }

        [MonoPInvokeCallback(typeof(DelegateVoid))]
        private static void OnPurchaseSuccess(int senderId) {
            try {
                if (purchaseCallbacks.TryGetValue(senderId, out PurchaseInfo info)) {
                    purchaseCallbacks.Remove(senderId);
                    info.onSuccess?.Invoke();
                }
            }
            catch (Exception exception) {
                Logger.CreateError(nameof(PrimeWebPayments), nameof(OnPurchaseSuccess), exception);
            }
        }

        [MonoPInvokeCallback(typeof(DelegateVoid))]
        private static void OnPurchaseError(int senderId) {
            try {
                if (purchaseCallbacks.TryGetValue(senderId, out PurchaseInfo info)) {
                    purchaseCallbacks.Remove(senderId);
                    info.onError?.Invoke();
                }
            }
            catch (Exception exception) {
                Logger.CreateError(nameof(PrimeWebPayments), nameof(OnPurchaseError), exception);
            }
        }

        [MonoPInvokeCallback(typeof(DelegateString))]
        private static void OnUpdatePurchases(int senderId, string json) {
            Logger.CreateText(nameof(PrimeWebPayments), nameof(OnUpdatePurchases), Naming.Quote(json));
            try {
                if (getPurchasesCallbacks.TryGetValue(senderId, out var info)) {
                    getPurchasesCallbacks.Remove(senderId);
                    PurchasesArray purchasesArray = JsonUtility.FromJson<PurchasesArray>(json);
                    Logger.CreateText(nameof(PrimeWebPayments), nameof(OnUpdatePurchases), Naming.Quote(string.Join(", ", purchasesArray.Purchases)));
                    info.onSuccess?.Invoke(purchasesArray.Purchases);
                }
            }
            catch (Exception exception) {
                Logger.CreateError(nameof(PrimeWebPayments), nameof(OnUpdatePurchases), exception);
            }
        }

        private class PurchaseInfo {
            public string productTag;
            public Action onSuccess;
            public Action onError;
            public Action onAccountWarning;
        }

        private class GetPurchasesInfo {
            public Action<string[]> onSuccess;
            public Action<Transaction[], string[]> onTransactionData;
        }

        private static readonly Dictionary<int, PurchaseInfo> purchaseCallbacks = new();
        private static readonly Dictionary<int, GetPurchasesInfo> getPurchasesCallbacks = new();

        private readonly ILanguageInfo languageInfo;

        public PrimeWebPayments(IData data, ILanguageInfo languageInfo) : base(data) {
            this.languageInfo = languageInfo;
            SetInitialized();
        }

        private void ShowMsnAccountWarning() {
            var settings = new PlatformSettings(PreferencesReader.CreateReader()).msn;
            if (!settings.showPaymentWarning) return;
            LanguageType language = settings.paymentWarningLanguage < 0 ? languageInfo.Current : (LanguageType)settings.paymentWarningLanguage;
            primeSDK_payments_setWarningVisible(true);
            try {
                AdsContinuePromptView.ShowMessage(settings.GetPaymentWarningMessage(language), () => primeSDK_payments_setWarningVisible(false));
            }
            catch { primeSDK_payments_setWarningVisible(false); throw; }
        }

        protected override ProductData GetProductDataImpl(string productTag) {
            float price = primeSDK_payments_getProductPrice(productTag);
            if (YouTubePlayablesBridge.IsActive && price < 0) return DefaultProduct;
            string currency = primeSDK_payments_getProductCurrency(productTag);
            return new ProductData(productTag, price, currency);
        }

        protected override bool IsAlreadyPurchasedImpl(string productTag) {
            return primeSDK_payments_isProductPurchased(productTag);
        }

        protected override void PurchaseImpl(string productTag, Action onSuccess, Action onError = null) {
            int senderId = nextCallbackId++;
            purchaseCallbacks[senderId] = new PurchaseInfo() {
                productTag = productTag,
                onSuccess = () => {
                    SupplyProduct(productTag, onSuccess, true);
                },
                onError = onError,
                onAccountWarning = ShowMsnAccountWarning
            };
            if (primeSDK_payments_usesTransactions()) {
                primeSDK_payments_purchaseTransaction(senderId, productTag, OnTransactionPurchased, OnTransactionPurchaseError);
            }
            else {
                primeSDK_payments_purchase(senderId, productTag, OnPurchaseSuccess, OnPurchaseError);
            }
        }

        protected override void RestorePurchasesImpl(Action<IRestoreData> onRestoreData) {
            int senderId = nextCallbackId++;
            if (primeSDK_payments_usesTransactions()) {
                getPurchasesCallbacks[senderId] = new() {
                    onTransactionData = (transactions, purchases) => {
                        Purchases = purchases;
                        onRestoreData?.Invoke(new TransactionRestoreData(this, transactions, purchases));
                    }
                };
                primeSDK_payments_getTransactions(senderId, OnTransactionsRestored);
                return;
            }
            getPurchasesCallbacks[senderId] = new() {
                onSuccess = (purchases) => {
                    Logger.CreateText(nameof(PrimeWebPayments), nameof(RestorePurchasesImpl), "onSuccess", purchases);
                    Purchases = purchases;
                    IRestoreData restoreData = new RestoreData(this, Purchases);
                    onRestoreData?.Invoke(restoreData);
                }
            };
            primeSDK_payments_updatePurchases(senderId, OnUpdatePurchases);
        }

    }

}
