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
        private readonly Label winTotal;
        private readonly Button motorButton;
        private readonly Button pickaxeButton;
        private readonly Button scannerButton;
        private readonly Button dynamiteButton;
        private readonly Label dynamitePrice;
        private readonly Label scannerUnlock;
        private readonly Label dynamiteUnlock;
        private readonly Label oreSales;
        private readonly Label motorPrice;
        private readonly Label pickaxePrice;
        private readonly Label scannerPrice;
        private readonly Label pickaxeName;
        private readonly Label pickaxeStats;
        private readonly VisualElement pickaxeImage;
        private readonly Label coins;
        private readonly Label goalProgress;
        private readonly Label message;
        private readonly Label reply;
        private readonly Label income;

        internal MarketView(Transform owner, Action<ShredderShop.Offer> buy, Action close,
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
            shade = root.Q("shade");
            receipt = root.Q("receipt");
            receipt.pickingMode = PickingMode.Ignore;
            receipt.Query<VisualElement>().ForEach(element => element.pickingMode = PickingMode.Ignore);
            winScreen = root.Q("winScreen");
            winTotal = root.Q<Label>("winTotal");
            motorButton = root.Q<Button>("buyMotor");
            pickaxeButton = root.Q<Button>("buyPickaxe");
            scannerButton = root.Q<Button>("buyScanner");
            dynamiteButton = root.Q<Button>("buyDynamite");
            dynamitePrice = root.Q<Label>("dynamitePrice");
            scannerUnlock = root.Q<Label>("scannerUnlock");
            dynamiteUnlock = root.Q<Label>("dynamiteUnlock");
            oreSales = root.Q<Label>("oreSales");
            motorPrice = root.Q<Label>("motorPrice");
            pickaxePrice = root.Q<Label>("pickaxePrice");
            scannerPrice = root.Q<Label>("scannerPrice");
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
            motorButton.clicked += () => buy(ShredderShop.Offer.Motor);
            pickaxeButton.clicked += () => buy(ShredderShop.Offer.Pickaxe);
            scannerButton.clicked += () => buy(ShredderShop.Offer.Scanner);
            dynamiteButton.clicked += () => buy(ShredderShop.Offer.Dynamite);
            SetOpen(false);
            HideReceipt();
        }

        internal void SetOpen(bool open)
        {
            shade.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            if (open) HideReceipt();
        }

        internal void UpdateShop(ShredderShop shop, int balance, int earnedCoins, int goal, bool motorOwned,
            bool hasShredder, PlayerMining mining, IndustrialScanner scanner, string feedback)
        {
            var nextPickaxe = mining.NextPickaxe;
            var displayedPickaxe = nextPickaxe ?? mining.CurrentPickaxe;
            int damage = mining.HitDamage + (nextPickaxe != null ? 1 : 0);
            float rate = mining.SwingRate + (nextPickaxe != null ? PlayerMining.SpeedPerTier : 0f);
            pickaxeStats.text = $"{damage} Schaden · {rate:0.#}× Tempo";
            motorButton.SetEnabled(!motorOwned && hasShredder && balance >= ShredderShop.MotorPrice);
            pickaxeButton.SetEnabled(nextPickaxe != null && mining.HasPickaxe && balance >= ShredderShop.PickaxePrice);
            bool canUpgrade = scanner != null && scanner.CanUpgradeScanner;
            oreSales.text = $"Verkaufte Erze · {shop.OresSold} (Smaragde und Rubine)";
            bool scannerUnlocked = UpdateUnlock(scannerUnlock, shop, ShredderShop.Offer.Scanner);
            bool dynamiteUnlocked = UpdateUnlock(dynamiteUnlock, shop, ShredderShop.Offer.Dynamite);
            scannerButton.SetEnabled(scannerUnlocked && canUpgrade && balance >= ShredderShop.ScannerPrice);
            dynamiteButton.SetEnabled(dynamiteUnlocked && shop.CanStockDynamite && balance >= ShredderShop.DynamitePrice);
            dynamitePrice.text = shop.CanStockDynamite ? $"{ShredderShop.DynamitePrice} Münzen" : "Nicht verfügbar";
            scannerPrice.text = canUpgrade ? $"{ShredderShop.ScannerPrice} Münzen" :
                scanner != null && scanner.HasEnhancedScanner ? "Gekauft" : "Nicht verfügbar";
            pickaxeName.text = displayedPickaxe?.name ?? mining.PickaxeName;
            if (displayedPickaxe?.icon != null) pickaxeImage.style.backgroundImage = new StyleBackground(displayedPickaxe.icon);
            motorPrice.text = motorOwned ? "Gekauft" : !hasShredder ? "Schredder mitbringen" : $"{ShredderShop.MotorPrice} Münzen";
            pickaxePrice.text = nextPickaxe == null ? "Höchste Stufe" : !mining.HasPickaxe ? "Erst aufheben" : $"{ShredderShop.PickaxePrice} Münzen";
            coins.text = $"{balance} Münzen";
            goalProgress.text = $"Demo-Ziel · {earnedCoins} / {goal} verdient";
            message.text = feedback ?? string.Empty;
            message.style.display = string.IsNullOrEmpty(feedback) ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private static bool UpdateUnlock(Label label, ShredderShop shop, ShredderShop.Offer offer)
        {
            int required = shop.RequiredSales(offer);
            bool unlocked = shop.OresSold >= required;
            label.style.display = unlocked ? DisplayStyle.None : DisplayStyle.Flex;
            label.text = $"Gesperrt · {shop.OresSold}/{required} Erze verkauft";
            return unlocked;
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

        internal void ShowWin(int earnedCoins, int goal)
        {
            SetOpen(false);
            HideReceipt();
            winTotal.text = $"{earnedCoins} / {goal} Münzen verdient";
            winScreen.style.display = DisplayStyle.Flex;
        }


        internal void Dispose()
        {
            if (document != null) UnityEngine.Object.Destroy(document.gameObject);
            UnityEngine.Object.Destroy(panel);
        }
    }
}
