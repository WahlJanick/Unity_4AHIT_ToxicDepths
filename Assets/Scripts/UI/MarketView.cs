using System;
using ToxicDepths.Mining;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Offer = ToxicDepths.ShredderShop.Offer;

namespace ToxicDepths.UI
{
    internal sealed class MarketView
    {
        private readonly PanelSettings panel;
        private readonly UIDocument document;
        private readonly Camera worldCamera;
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
        private readonly Button toolsTab;
        private readonly Button itemsTab;
        private readonly VisualElement toolsList;
        private readonly VisualElement itemsList;
        private readonly Button motorButton;
        private readonly Button pickaxeButton;
        private readonly Button scannerButton;
        private readonly Button dynamiteButton;
        private readonly Label pickaxeName;
        private readonly VisualElement pickaxeImage;
        private readonly Label offerTooltip;
        private readonly IVisualElementScheduledItem tooltipDelay;
        private VisualElement hoveredOffer;
        private readonly Label reply;
        private readonly Label income;

        internal MarketView(Transform owner, Camera worldCamera, Action<Offer> buy, Action close,
            Action restart, Action mainMenu)
        {
            this.worldCamera = worldCamera;
            panel = ScriptableObject.CreateInstance<PanelSettings>();
            panel.themeStyleSheet = Resources.Load<ThemeStyleSheet>("Sepp/MarketTheme");
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(960, 540);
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
            receipt.style.borderLeftColor = ToxicTheme.Accent;
            receipt.pickingMode = PickingMode.Ignore;
            receipt.Query<VisualElement>().ForEach(element => element.pickingMode = PickingMode.Ignore);
            winScreen = root.Q("winScreen");
            ToxicTheme.Apply(winScreen);
            winScreen.Query<Button>().ForEach(ToxicTheme.StyleButton);
            ToxicTheme.Outline(winScreen.Q(className: "win-card"), 0.62f);
            exitHint = root.Q<Label>("exitHint");
            exitDialogue = root.Q("exitDialogue");
            exitLine = root.Q<Label>("exitLine");
            exitBalance = root.Q<Label>("exitBalance");
            payExit = root.Q<Button>("payExit");
            leaveExit = root.Q<Button>("leaveExit");
            ToxicTheme.Apply(exitDialogue);
            exitDialogue.Query<Button>().ForEach(ToxicTheme.StyleButton);
            winTotal = root.Q<Label>("winTotal");
            toolsTab = root.Q<Button>("toolsTab");
            itemsTab = root.Q<Button>("itemsTab");
            toolsList = root.Q("toolsList");
            itemsList = root.Q("itemsList");
            offerTooltip = root.Q<Label>("offerTooltip");
            tooltipDelay = offerTooltip.schedule.Execute(ShowTooltip);
            tooltipDelay.Pause();
            motorButton = BindOffer(root, "buyMotor", Offer.Motor, buy);
            pickaxeButton = BindOffer(root, "buyPickaxe", Offer.Pickaxe, buy);
            scannerButton = BindOffer(root, "buyScanner", Offer.Scanner, buy);
            dynamiteButton = BindOffer(root, "buyDynamite", Offer.Dynamite, buy);
            pickaxeName = root.Q<Label>("pickaxeName");
            pickaxeImage = root.Q("pickaxeImage");
            reply = root.Q<Label>("reply");
            income = root.Q<Label>("income");
            root.Q<Button>("close").clicked += close;
            root.Q<Button>("restartRound").clicked += restart;
            root.Q<Button>("mainMenu").clicked += mainMenu;
            toolsTab.clicked += () => SelectTab(false);
            itemsTab.clicked += () => SelectTab(true);
            SetOpen(false);
            HideReceipt();
        }

        private Button BindOffer(VisualElement root, string name, Offer offer, Action<Offer> buy)
        {
            var button = root.Q<Button>(name);
            button.Q<Label>(className: "offer-price").text = ShredderShop.GetPrice(offer).ToString();
            button.clicked += () => buy(offer);

            var row = button.parent;
            row.RegisterCallback<PointerEnterEvent>(evt =>
            {
                if (evt.pointerType != UnityEngine.UIElements.PointerType.mouse) return;
                hoveredOffer = row;
                tooltipDelay.ExecuteLater(450);
            });
            row.RegisterCallback<PointerLeaveEvent>(evt =>
            {
                if (hoveredOffer == row) HideTooltip();
            });
            return button;
        }

        internal void SetOpen(bool open)
        {
            shade.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            if (open)
            {
                MarketBlurFeature.ShopCamera = worldCamera;
                SelectTab(false);
                HideReceipt();
            }
            else
            {
                if (MarketBlurFeature.ShopCamera == worldCamera) MarketBlurFeature.ShopCamera = null;
                HideTooltip();
            }
        }

        internal void SelectTab(bool showItems)
        {
            if (itemsTab.ClassListContains("shop-tab--active") != showItems) HideTooltip();
            toolsTab.EnableInClassList("shop-tab--active", !showItems);
            itemsTab.EnableInClassList("shop-tab--active", showItems);
            toolsList.EnableInClassList("shop-list--hidden", showItems);
            itemsList.EnableInClassList("shop-list--hidden", !showItems);
        }

        internal void UpdateShop(ShredderShop shop, PlayerMining mining)
        {
            var nextPickaxe = mining.NextPickaxe;
            var displayedPickaxe = nextPickaxe ?? mining.CurrentPickaxe;
            pickaxeName.text = $"{displayedPickaxe?.name ?? mining.PickaxeName}-Spitzhacke";
            pickaxeImage.style.backgroundImage = displayedPickaxe?.icon != null
                ? new StyleBackground(displayedPickaxe.icon)
                : new StyleBackground(StyleKeyword.Null);

            int damage = mining.HitDamage + (nextPickaxe != null ? 1 : 0);
            float rate = mining.SwingRate + (nextPickaxe != null ? PlayerMining.SpeedPerTier : 0f);
            UpdateOffer(motorButton, shop, Offer.Motor, "Halbiert die Verarbeitungszeit des Schredders.");
            UpdateOffer(pickaxeButton, shop, Offer.Pickaxe, $"{damage} Schaden · {rate:0.#}× Tempo");
            UpdateOffer(scannerButton, shop, Offer.Scanner, "Größeres Scanfeld. Scannt mehrere Erze gleichzeitig.");
            UpdateOffer(dynamiteButton, shop, Offer.Dynamite, "Einmalig. Zum Werfen Q halten und loslassen.");

            if (offerTooltip.style.display == DisplayStyle.Flex) ShowTooltip();
        }

        private static void UpdateOffer(Button button, ShredderShop shop, Offer offer, string description)
        {
            string reason = shop.GetPurchaseBlockReason(offer);
            button.SetEnabled(reason == null);
            button.EnableInClassList("buy--locked", shop.OresSold < shop.RequiredSales(offer));
            button.parent.userData = reason == null ? description : $"{reason}\n{description}";
        }

        private void ShowTooltip()
        {
            if (hoveredOffer?.userData is not string text) return;
            Rect row = hoveredOffer.worldBound;
            Rect backdrop = shade.worldBound;
            offerTooltip.style.left = row.xMin - backdrop.xMin;
            offerTooltip.style.top = row.yMax - backdrop.yMin + 5;
            offerTooltip.style.maxWidth = row.width;
            offerTooltip.text = text;
            offerTooltip.style.display = DisplayStyle.Flex;
        }

        private void HideTooltip()
        {
            hoveredOffer = null;
            tooltipDelay.Pause();
            offerTooltip.style.display = DisplayStyle.None;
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
            SetOpen(false);
            if (document != null) UnityEngine.Object.Destroy(document.gameObject);
            UnityEngine.Object.Destroy(panel);
        }
    }
}
