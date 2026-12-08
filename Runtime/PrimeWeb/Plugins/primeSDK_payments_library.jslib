const primeSDK_payments_library = {

    primeSDK_payments_getProductPrice: function (productTagUTF8) {
        const productTag = UTF8ToString(productTagUTF8);
        return Module.primeSDK.payments.getProductPrice(productTag);
    },

    primeSDK_payments_getProductCurrency: function (productTagUTF8) {
        const productTag = UTF8ToString(productTagUTF8);
        const currency = Module.primeSDK.payments.getProductCurrency(productTag);
        return Module.allocateString(currency);
    },

    primeSDK_payments_isProductPurchased: function (productTagUTF8) {
        const productTag = UTF8ToString(productTagUTF8);
        return Module.primeSDK.payments.isProductPurchased(productTag);
    },

    primeSDK_payments_purchase: function (senderId, productTagUTF8, onSuccessPtr, onErrorPtr) {
        const productTag = UTF8ToString(productTagUTF8);
        const onSuccess = () => {
            Module.invokeMonoPCallback(senderId, onSuccessPtr);
        };
        const onError = () => {
            Module.invokeMonoPCallback(senderId, onErrorPtr);
        };
        Module.primeSDK.payments.purchase(productTag, onSuccess, onError);
    },

    primeSDK_payments_usesTransactions: function () {
        return !!Module.primeSDK.payments.usesTransactions;
    },

    primeSDK_payments_purchaseTransaction: function (senderId, productTagUTF8, onSuccessPtr, onErrorPtr) {
        const tag = UTF8ToString(productTagUTF8);
        Module.primeSDK.payments.purchase(tag, transaction => {
            const orderPtr = Module.allocateString(transaction.orderId);
            Module.invokeMonoPCallback(senderId, onSuccessPtr, orderPtr);
        }, error => {
            const codePtr = Module.allocateString(error && error.code || '');
            Module.invokeMonoPCallback(senderId, onErrorPtr, codePtr);
        });
    },

    primeSDK_payments_setWarningVisible: function (visible) {
        Module.PrimeSDK.pause.register('msn.paymentWarning', !!visible);
    },

    primeSDK_payments_confirmTransaction: function (orderIdUTF8) {
        const orderId = UTF8ToString(orderIdUTF8);
        Module.primeSDK.payments.confirmTransaction(orderId).catch(error => {
            console.error('PrimeSDK MSN fulfillment pending:', error);
        });
    },

    primeSDK_payments_claimTransaction: function (orderIdUTF8) {
        try { return Module.primeSDK.payments.claimTransaction(UTF8ToString(orderIdUTF8)); }
        catch (error) { console.error('PrimeSDK MSN grant unavailable:', error); return false; }
    },

    primeSDK_payments_releaseTransaction: function (orderIdUTF8) {
        Module.primeSDK.payments.releaseTransaction(UTF8ToString(orderIdUTF8));
    },

    primeSDK_payments_getTransactions: function (senderId, onSuccessPtr) {
        (async () => {
            let transactions = [];
            let purchases = [];
            try {
                await Module.primeSDK.payments.updatePurchases();
                transactions = Module.primeSDK.payments.getPendingTransactions();
                purchases = Module.primeSDK.payments.purchases;
            } catch (error) { console.error('PrimeSDK MSN restore failed:', error); }
            const jsonPtr = Module.allocateString(JSON.stringify({ Transactions: transactions, Purchases: purchases }));
            Module.invokeMonoPCallback(senderId, onSuccessPtr, jsonPtr);
        })();
    },

    primeSDK_payments_updatePurchases: function (senderId, onSuccessPtr) {
        (async () => {
            await Module.primeSDK.payments.updatePurchases();
            const purchasesJson = JSON.stringify({
                Purchases: Module.primeSDK.payments.purchases
            });
            const purchasesJsonPtr = Module.allocateString(purchasesJson);
            Module.invokeMonoPCallback(senderId, onSuccessPtr, purchasesJsonPtr);
        })();
    },

};
mergeInto(LibraryManager.library, primeSDK_payments_library);
