using PrimeGames.SDK.Common;

namespace PrimeGames.SDK.PrimeWeb {
    public static class MsnPaymentWarning {
        public static string GetMessage(LanguageType language) => language switch {
            LanguageType.Russian => "Для покупок нужен личный аккаунт Microsoft. Рабочие и учебные аккаунты не поддерживаются.\n\nНажмите, чтобы продолжить.",
            LanguageType.Japanese => "購入には個人用 Microsoft アカウントが必要です。職場や学校のアカウントは対応していません。\n\nタップして続けてください。",
            LanguageType.Chinese => "购买需要使用个人 Microsoft 帐户。不支持工作或学校帐户。\n\n点击继续。",
            LanguageType.Turkish => "Satın almak için kişisel bir Microsoft hesabı gereklidir. İş veya okul hesapları desteklenmez.\n\nDevam etmek için dokunun.",
            LanguageType.Hindi => "खरीदारी के लिए व्यक्तिगत Microsoft खाते की आवश्यकता है। कार्यस्थल या स्कूल के खाते समर्थित नहीं हैं।\n\nजारी रखने के लिए टैप करें।",
            LanguageType.Korean => "구매하려면 개인 Microsoft 계정이 필요합니다. 회사 또는 학교 계정은 지원되지 않습니다.\n\n탭하여 계속하세요.",
            LanguageType.Portuguese => "As compras exigem uma conta pessoal da Microsoft. Contas de trabalho ou escolares não são compatíveis.\n\nToque para continuar.",
            LanguageType.Indonesian => "Pembelian memerlukan akun Microsoft pribadi. Akun kerja atau sekolah tidak didukung.\n\nKetuk untuk melanjutkan.",
            LanguageType.German => "Für Käufe ist ein persönliches Microsoft-Konto erforderlich. Geschäfts- oder Schulkonten werden nicht unterstützt.\n\nZum Fortfahren tippen.",
            LanguageType.Spanish => "Las compras requieren una cuenta personal de Microsoft. No se admiten cuentas de trabajo o educativas.\n\nToca para continuar.",
            LanguageType.Italian => "Per gli acquisti è necessario un account Microsoft personale. Gli account aziendali o dell'istituto di istruzione non sono supportati.\n\nTocca per continuare.",
            LanguageType.Ukrainian => "Для покупок потрібен особистий обліковий запис Microsoft. Робочі та навчальні облікові записи не підтримуються.\n\nНатисніть, щоб продовжити.",
            LanguageType.Polish => "Zakupy wymagają osobistego konta Microsoft. Konta służbowe lub szkolne nie są obsługiwane.\n\nDotknij, aby kontynuować.",
            LanguageType.French => "Les achats nécessitent un compte Microsoft personnel. Les comptes professionnels ou scolaires ne sont pas pris en charge.\n\nAppuyez pour continuer.",
            LanguageType.Danish => "Køb kræver en personlig Microsoft-konto. Arbejds- eller skolekonti understøttes ikke.\n\nTryk for at fortsætte.",
            LanguageType.Czech => "K nákupům je potřeba osobní účet Microsoft. Pracovní ani školní účty nejsou podporovány.\n\nKlepnutím pokračujte.",
            LanguageType.Afrikaans => "Aankope vereis 'n persoonlike Microsoft-rekening. Werk- of skoolrekeninge word nie ondersteun nie.\n\nTik om voort te gaan.",
            LanguageType.Icelandic => "Kaup krefjast persónulegs Microsoft-reiknings. Vinnu- eða skólareikningar eru ekki studdir.\n\nPikkaðu til að halda áfram.",
            LanguageType.Norwegian => "Kjøp krever en personlig Microsoft-konto. Jobb- eller skolekontoer støttes ikke.\n\nTrykk for å fortsette.",
            LanguageType.Swedish => "Köp kräver ett personligt Microsoft-konto. Arbets- eller skolkonton stöds inte.\n\nTryck för att fortsätta.",
            LanguageType.Dutch => "Voor aankopen is een persoonlijk Microsoft-account vereist. Werk- of schoolaccounts worden niet ondersteund.\n\nTik om door te gaan.",
            LanguageType.Slovak => "Na nákupy je potrebné osobné konto Microsoft. Pracovné ani školské kontá nie sú podporované.\n\nPokračujte klepnutím.",
            LanguageType.Thai => "การซื้อต้องใช้บัญชี Microsoft ส่วนบุคคล ไม่รองรับบัญชีที่ทำงานหรือสถานศึกษา\n\nแตะเพื่อดำเนินการต่อ",
            LanguageType.Vietnamese => "Việc mua hàng yêu cầu tài khoản Microsoft cá nhân. Tài khoản cơ quan hoặc trường học không được hỗ trợ.\n\nNhấn để tiếp tục.",
            _ => "Purchases require a personal Microsoft account. Work or school accounts are not supported.\n\nTap to continue."
        };
    }
}
