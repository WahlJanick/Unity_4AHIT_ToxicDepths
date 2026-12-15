using System;
using ToxicDepths.Mining;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.SceneManagement;

namespace ToxicDepths.UI
{
    internal sealed class MarketView
    {
        private readonly PanelSettings panel;
        private readonly UIDocument document;
        private readonly VisualElement shade;
        private readonly VisualElement receipt;
        private readonly VisualElement winScreen;
        private readonly Label exitHint;
        private readonly VisualElement exitDialogue;
        private readonly Label exitLine;
        private readonly Label exitBalance;
        private readonly Button payExit;
        private readonly Button leaveExit;
        private readonly Label winTotal;
        private readonly Button motorButton;
        private readonly Button pickaxeButton;
        private readonly Label motorPrice;
        private readonly Label pickaxePrice;
        private readonly Label pickaxeName;
        private readonly Label pickaxeStats;
        private readonly VisualElement pickaxeImage;
        private readonly Label coins;
        private readonly Label goalProgress;
        private readonly Label message;
        private readonly Label reply;
        private readonly Label income;

        internal MarketView(Transform owner, Action<ShredderShop.Upgrade> buy, Action close,
            Action restart, Action mainMenu)
        {
            panel = ScriptableObject.CreateInstance<PanelSettings>();
            panel.themeStyleSheet = Resources.Load<ThemeStyleSheet>("Sepp/MarketTheme");
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(960, 600);
            panel.screenMatchMode = PanelScreenMatchMode.Expand;
            panel.sortingOrder = 200;

            var host = new GameObject("Sepp Market");
            SceneManager.MoveGameObjectToScene(host, owner.gameObject.scene);
            document = host.AddComponent<UIDocument>();
            document.panelSettings = panel;
            document.visualTreeAsset = Resources.Load<VisualTreeAsset>("Sepp/Market");
            var root = document.rootVisualElement;
            root.pickingMode = PickingMode.Ignore;
            ToxicTheme.Apply(root);
            root.Query<Button>().ForEach(ToxicTheme.StyleButton);
            root.Query<VisualElement>(className: "ledger").ForEach(card => ToxicTheme.Outline(card, 0.62f));
            shade = root.Q("shade");
            receipt = root.Q("receipt");
            receipt.style.borderLeftColor = ToxicTheme.Accent;
            receipt.pickingMode = PickingMode.Ignore;
            receipt.Query<VisualElement>().ForEach(element => element.pickingMode = PickingMode.Ignore);
            winScreen = root.Q("winScreen");
            exitHint = root.Q<Label>("exitHint");
            exitDialogue = root.Q("exitDialogue");
            exitLine = root.Q<Label>("exitLine");
            exitBalance = root.Q<Label>("exitBalance");
            payExit = root.Q<Button>("payExit");
            leaveExit = root.Q<Button>("leaveExit");
            winTotal = root.Q<Label>("winTotal");
            motorButton = root.Q<Button>("buyMotor");
            pickaxeButton = root.Q<Button>("buyPickaxe");
            motorPrice = root.Q<Label>("motorPrice");
            pickaxePrice = root.Q<Label>("pickaxePrice");
            pickaxeStats = root.Q<Label>("pickaxeStats");
            pickaxeName = root.Q<Label>("pickaxeName");
            pickaxeImage = root.Q("pickaxeImage");
            coins = root.Q<Label>("coins");
            goalProgress = root.Q<Label>("goalProgress");
            message = root.Q<Label>("message");
            reply = root.Q<Label>("reply");
            income = root.Q<Label>("income");
            root.Q<Button>("close").clicked += close;
            root.Q<Button>("restartRound").clicked += restart;
            root.Q<Button>("mainMenu").clicked += mainMenu;
            motorButton.clicked += () => buy(ShredderShop.Upgrade.Motor);
            pickaxeButton.clicked += () => buy(ShredderShop.Upgrade.Pickaxe);
            SetOpen(false);
            HideReceipt();
        }

        internal void SetOpen(bool open)
        {
            shade.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            if (open) HideReceipt();
        }

        internal void UpdateShop(int balance, bool exitPaid, int exitFee, bool motorOwned,
            bool hasShredder, PlayerMining mining, string feedback)
        {
            var nextPickaxe = mining.NextPickaxe;
            var displayedPickaxe = nextPickaxe ?? mining.CurrentPickaxe;
            int damage = mining.HitDamage + (nextPickaxe != null ? 1 : 0);
            float rate = mining.SwingRate + (nextPickaxe != null ? PlayerMining.SpeedPerTier : 0f);
            pickaxeStats.text = $"{damage} Schaden · {rate:0.#}× Tempo";
            motorButton.SetEnabled(!motorOwned && hasShredder && balance >= ShredderShop.MotorPrice);
            pickaxeButton.SetEnabled(nextPickaxe != null && mining.HasPickaxe && balance >= ShredderShop.PickaxePrice);
            pickaxeName.text = displayedPickaxe?.name ?? mining.PickaxeName;
            if (displayedPickaxe?.icon != null) pickaxeImage.style.backgroundImage = new StyleBackground(displayedPickaxe.icon);
            motorPrice.text = motorOwned ? "Gekauft" : !hasShredder ? "Schredder mitbringen" : $"{ShredderShop.MotorPrice} Münzen";
            pickaxePrice.text = nextPickaxe == null ? "Höchste Stufe" : !mining.HasPickaxe ? "Erst aufheben" : $"{ShredderShop.PickaxePrice} Münzen";
            coins.text = $"{balance} Münzen";
            goalProgress.text = exitPaid ? "Ausgang offen · Geh durch den Tunnel"
                : $"Bei Thomas am Ausgang bezahlen · {balance} / {exitFee} Münzen";
            message.text = feedback ?? string.Empty;
            message.style.display = string.IsNullOrEmpty(feedback) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        internal void ShowReceipt(ShredderOutputPickup.Kind kind, int price)
        {
            reply.text = kind switch
            {
                ShredderOutputPickup.Kind.Emerald => "Mmh, die grünen mag ich am liebsten!",
                ShredderOutputPickup.Kind.Ruby => "Ein Rubin! Dafür zahl ich extra.",
                _ => "Knusprig! Genau mein Geschmack."
            };
            income.text = $"+{price}";
            receipt.style.opacity = 1f;
            receipt.style.display = DisplayStyle.Flex;
        }

        internal void FadeReceipt(float remaining)
        {
            receipt.style.opacity = Mathf.Clamp01(remaining * 3f);
        }

        internal void HideReceipt() => receipt.style.display = DisplayStyle.None;

        internal void BindExit(Action pay, Action close)
        {
            payExit.clicked += pay;
            leaveExit.clicked += close;
        }

        internal void SetExitHint(bool visible, bool paid)
        {
            exitHint.text = paid ? "Der Weg ist frei. Geh durch den Tunnel!" : "[E]  Mit Thomas sprechen";
            exitHint.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        internal void ShowExitDialogue(int balance, int fee)
        {
            HideReceipt();
            exitLine.text = $"Der Tunnel ist gesperrt. Zahl mir {fee} Münzen und du bist frei.";
            int missing = fee - balance;
            string status = missing switch
            {
                > 1 => $"Dir fehlen noch {missing} Münzen.",
                1 => "Dir fehlt noch eine Münze.",
                _ => $"Nach der Zahlung: {balance - fee}"
            };
            exitBalance.text = $"Guthaben: {balance}  ·  {status}";
            payExit.text = $"{fee} Münzen zahlen";
            payExit.SetEnabled(missing <= 0);
            exitDialogue.style.display = DisplayStyle.Flex;
            (missing > 0 ? leaveExit : payExit).Focus();
        }

        internal void HideExitDialogue() => exitDialogue.style.display = DisplayStyle.None;

        internal void ShowWin(int exitFee)
        {
            SetOpen(false);
            HideReceipt();
            winTotal.text = $"{exitFee} Münzen an Thomas bezahlt";
            winScreen.style.display = DisplayStyle.Flex;
            winScreen.schedule.Execute(() => winScreen.AddToClassList("escaped"));
        }


        internal void Dispose()
        {
            if (document != null) UnityEngine.Object.Destroy(document.gameObject);
            UnityEngine.Object.Destroy(panel);
        }
    }
}
