using System;
using System.Collections.Generic;

namespace DK61SE
{
    /// <summary>Testi fuori dall'interfaccia web, condivisi con il setup. La chiave è il testo italiano; inglese se la lingua è sconosciuta.</summary>
    static class L
    {
        public const string Default = "en";
        public static string Current = Default;
        public static bool Known(string lang) => lang == "en" || lang == "zh" || lang == "it";
        public static string T(string it, params object[] args)
        {
            var s = Current != "it" && Texts.TryGetValue(it, out var t) ? t[Current == "zh" ? 1 : 0] : it;
            return args.Length > 0 ? string.Format(s, args) : s;
        }
        public static IEnumerable<KeyValuePair<string, string[]>> All => Texts;
        static readonly Dictionary<string, string[]> Texts = new Dictionary<string, string[]>
        {
            // programma
            ["Profilo"] = new[] { "Profile", "配置" },
            ["Macro"] = new[] { "Macro", "宏" },
            ["simulazione"] = new[] { "simulation", "模拟" },
            ["Apri DK61SE"] = new[] { "Open DK61SE", "打开 DK61SE" },
            ["Sospendi tutto"] = new[] { "Pause everything", "暂停全部功能" },
            ["Esci"] = new[] { "Exit", "退出" },
            ["La tastiera non ha accettato il comando delle luci"] = new[] { "The keyboard didn’t accept the lighting command", "键盘未接受灯光指令" },
            ["Luci di fabbrica ripristinate"] = new[] { "Factory lighting restored", "已恢复出厂灯光" },
            ["La tastiera non ha accettato il ripristino"] = new[] { "The keyboard didn’t accept the restore command", "键盘未接受恢复指令" },
            ["Profili DK61SE"] = new[] { "DK61SE profiles", "DK61SE 配置" },
            ["Profili e macro salvati"] = new[] { "Profiles and macros saved", "配置和宏已保存" },
            ["Non riesco a scrivere in quella cartella"] = new[] { "Can’t write to that folder", "无法写入该文件夹" },
            ["Questo file non contiene profili DK61SE"] = new[] { "This file doesn’t contain DK61SE profiles", "此文件不包含 DK61SE 配置" },
            ["I profili e le macro attuali verranno sostituiti con quelli del file. Continuare?"] = new[] { "Your current profiles and macros will be replaced with the ones in the file. Continue?", "当前的配置和宏将被文件中的内容替换。是否继续？" },
            ["Importa"] = new[] { "Import", "导入" },
            ["Profili e macro caricati"] = new[] { "Profiles and macros loaded", "配置和宏已载入" },
            ["Non riesco a salvare le impostazioni"] = new[] { "Can’t save the settings", "无法保存设置" },
            ["Questa modifica non è stata salvata"] = new[] { "This change wasn’t saved", "此更改未保存" },
            ["Per mostrare la finestra serve WebView2, il componente gratuito di Microsoft già presente in Windows 11 e nella maggior parte dei PC con Windows 10.\n\nCercalo su microsoft.com come \"WebView2 Runtime\", installalo e riapri il programma."] = new[] { "The window needs WebView2, a free Microsoft component already included in Windows 11 and most Windows 10 PCs.\n\nSearch for \"WebView2 Runtime\" on microsoft.com, install it and reopen the app.", "显示窗口需要 WebView2。这是微软的免费组件，Windows 11 和大多数 Windows 10 电脑已自带。\n\n请在 microsoft.com 搜索“WebView2 Runtime”，安装后重新打开程序。" },
            // setup
            ["Installa DK61SE"] = new[] { "Install DK61SE", "安装 DK61SE" },
            ["Rimuovi DK61SE"] = new[] { "Remove DK61SE", "卸载 DK61SE" },
            ["Versione {0}"] = new[] { "Version {0}", "版本 {0}" },
            ["Il programma verrà tolto da questo PC. La tastiera continua a funzionare normalmente."] = new[] { "The app will be removed from this PC. Your keyboard keeps working normally.", "程序将从这台电脑中移除。键盘仍可正常使用。" },
            ["Tasti, Snap Key, macro, luci e profili della tua DK61SE."] = new[] { "Keys, Snap Key, macros, lighting and profiles for your DK61SE.", "为你的 DK61SE 设置按键、Snap Key、宏、灯光和配置。" },
            ["È già installato: puoi reinstallarlo senza perdere profili e macro."] = new[] { "Already installed: you can reinstall it without losing profiles and macros.", "程序已安装。重新安装不会丢失配置和宏。" },
            ["Aggiorna la versione {0}. Profili e macro restano."] = new[] { "Updates version {0}. Profiles and macros are kept.", "将从版本 {0} 更新，配置和宏会保留。" },
            ["Si installa solo per il tuo utente, senza permessi di amministratore."] = new[] { "Installs for your user only, no administrator rights needed.", "仅为当前用户安装，无需管理员权限。" },
            ["Elimina anche i miei profili e le macro"] = new[] { "Also delete my profiles and macros", "同时删除我的配置和宏" },
            ["Apri DK61SE all'avvio di Windows"] = new[] { "Open DK61SE when Windows starts", "随 Windows 启动 DK61SE" },
            ["Crea un collegamento sul desktop"] = new[] { "Create a desktop shortcut", "创建桌面快捷方式" },
            ["Installa"] = new[] { "Install", "安装" },
            ["Reinstalla"] = new[] { "Reinstall", "重新安装" },
            ["Aggiorna"] = new[] { "Update", "更新" },
            ["Rimuovi"] = new[] { "Remove", "卸载" },
            ["Annulla"] = new[] { "Cancel", "取消" },
            ["Chiudi"] = new[] { "Close", "关闭" },
            ["Riprova"] = new[] { "Try again", "重试" },
            ["Attendi…"] = new[] { "Please wait…", "请稍候…" },
            ["Qualcosa è andato storto: {0}"] = new[] { "Something went wrong: {0}", "出现错误：{0}" },
            ["DK61SE è ancora aperto. Chiudilo dall'icona vicino all'orologio (tasto destro, Esci) e riprova."] = new[] { "DK61SE is still open. Close it from the icon near the clock (right-click, Exit) and try again.", "DK61SE 仍在运行。请右键单击时钟旁的图标并选择“退出”，然后重试。" },
            ["Rimosso"] = new[] { "Removed", "已卸载" },
            ["DK61SE non è più su questo PC."] = new[] { "DK61SE is no longer on this PC.", "DK61SE 已从这台电脑中移除。" },
            ["Profili e macro sono stati conservati, nel caso lo reinstallassi."] = new[] { "Your profiles and macros were kept in case you reinstall it.", "配置和宏已保留，方便以后重新安装。" },
            ["Installato"] = new[] { "Installed", "安装完成" },
            ["Collega la tastiera con il cavo USB e premi Apri DK61SE.\n\nSe hai ancora il vecchio programma della tastiera, chiudilo: due insieme si disturbano.\nPer rimuovere DK61SE usa le Impostazioni di Windows, sezione App."] = new[] { "Connect the keyboard with the USB cable and press Open DK61SE.\n\nIf you still have the old keyboard software, close it: the two interfere with each other.\nTo remove DK61SE, go to Windows Settings, Apps.", "请用 USB 线连接键盘，然后点击“打开 DK61SE”。\n\n如果旧的键盘软件仍在运行，请将其关闭，两个程序会互相干扰。\n如需卸载，请前往 Windows 设置中的“应用”。" },
            ["Manca WebView2, il componente gratuito di Microsoft che mostra la finestra. Scaricalo dal sito Microsoft, installalo e poi apri DK61SE dal menu Start."] = new[] { "WebView2, the free Microsoft component that shows the window, is missing. Download it from Microsoft, install it, then open DK61SE from the Start menu.", "缺少用于显示窗口的微软免费组件 WebView2。请从微软网站下载并安装，然后从“开始”菜单打开 DK61SE。" },
            ["Apri la pagina di Microsoft"] = new[] { "Open the Microsoft page", "打开微软页面" },
            ["Configura la tastiera DK61SE"] = new[] { "Set up the DK61SE keyboard", "设置 DK61SE 键盘" },
        };
    }
}
