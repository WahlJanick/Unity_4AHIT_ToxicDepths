using ToxicDepths.Mining;
using ToxicDepths.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace ToxicDepths
{
    [RequireComponent(typeof(PlayerMovement), typeof(PlayerMining), typeof(ShredderPlacement))]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(120)]
    public sealed class ShredderShop : MonoBehaviour
    {
        internal enum Upgrade { Motor, Pickaxe }
        internal const int MotorPrice = 15;
        internal const int PickaxePrice = 10;
        internal const int EmeraldSalePrice = 5;
        internal const int StoneSalePrice = 1;
        internal const int RubySalePrice = 8;
        private const int EmeraldItem = 3;
        private const int StoneItem = 4;
        private const int RubyItem = 6;

        [SerializeField, Min(0)] private int startingEmeralds = 6;
        [UnityEngine.Serialization.FormerlySerializedAs("demoWinCoins")]
        [SerializeField, Min(1)] private int exitFee = 50;
        [SerializeField] private Sprite emeraldIcon;
        [SerializeField] private Sprite stoneIcon;
        [SerializeField] private Sprite rubyIcon;

        private PlayerMovement movement;
        private PlayerMining mining;
        private ShredderPlacement placement;
        private Rigidbody emeraldOutput;
        private Rigidbody stoneOutput;
        private Rigidbody rubyOutput;
        private bool isOpen;
        private int emeralds;
        private int stones;
        private int rubies;
        private CurrencyCount currencyCount;
        private int saleBalance;
        internal int Balance => saleBalance;
        internal int ExitFee => exitFee;
        internal bool ExitPaid { get; private set; }
        private float saleMessageUntil;
        private float timeScaleBeforeWin;
        private MarketView market;

        internal bool HasWon { get; private set; }

        internal Rigidbody SelectedOutput
        {
            get
            {
                var hotbar = placement.Hotbar;
                if (hotbar == null) return null;

                return hotbar.SelectedItem switch
                {
                    EmeraldItem when emeralds > 0 => emeraldOutput,
                    RubyItem when rubies > 0 => rubyOutput,
                    StoneItem when stones > 0 => stoneOutput,
                    _ => null
                };
            }
        }

        private void Awake()
        {
            movement = GetComponent<PlayerMovement>();
            mining = GetComponent<PlayerMining>();
            placement = GetComponent<ShredderPlacement>();
        }

        private void Start()
        {
            var shredder = placement.ShredderPrefab;
            if (shredder != null)
            {
                emeraldOutput = shredder.GetOutputPrefab(ShredderOutputPickup.Kind.Emerald);
                rubyOutput = shredder.GetOutputPrefab(ShredderOutputPickup.Kind.Ruby);
                stoneOutput = shredder.GetOutputPrefab(ShredderOutputPickup.Kind.Stone);
            }

            market = new MarketView(transform, TryBuy, () => SetOpen(false), RestartRound, ReturnToMainMenu);
            currencyCount = FindAnyObjectByType<CurrencyCount>();
            FindAnyObjectByType<ThomasExit>()?.Bind(movement, mining, this, market);
            emeralds = startingEmeralds;
            stones = 0;
            RefreshOutputSlots();
        }

        private void Update()
        {
            if (HasWon) return;

            if (saleMessageUntil > 0f)
            {
                float remaining = saleMessageUntil - Time.unscaledTime;
                if (remaining <= 0f || movement.IsInConversation || isOpen)
                {
                    market.HideReceipt();
                    saleMessageUntil = 0f;
                }
                else market.FadeReceipt(remaining);
            }

            Keyboard keyboard = Keyboard.current;
            if (isOpen)
            {
                if (keyboard == null) return;
                if (keyboard.bKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame) SetOpen(false);
                else if (keyboard.digit2Key.wasPressedThisFrame) TryBuy(Upgrade.Motor);
                else if (keyboard.digit3Key.wasPressedThisFrame) TryBuy(Upgrade.Pickaxe);
                return;
            }

            if (!movement.CanUseTools) return;
            if (keyboard != null && keyboard.bKey.wasPressedThisFrame)
            {
                SetOpen(true);
                return;
            }

            if (!mining.TryAim(out RaycastHit hit)) return;
            if (keyboard == null || !keyboard.eKey.wasPressedThisFrame || mining.IsCarryingOre || mining.InteractionUsedThisFrame)
                return;

            var body = hit.collider.attachedRigidbody;
            if (body == null || !body.TryGetComponent(out ShredderOutputPickup pickup))
                return;

            TryCollect(pickup);
        }

        internal bool TryCollect(ShredderOutputPickup pickup)
        {
            if (HasWon || pickup == null || mining.IsCarryingOre || !pickup.TryCollect()) return false;
            mining.MarkInteractionUsed();
            if (pickup.ItemKind == ShredderOutputPickup.Kind.Emerald) emeralds++;
            else if (pickup.ItemKind == ShredderOutputPickup.Kind.Ruby) rubies++;
            else stones++;
            RefreshOutputSlots();
            return true;
        }

        internal bool TryThrowSelected(float speed, float charge)
        {
            if (HasWon) return false;

            var output = SelectedOutput;
            var camera = mining.ViewCamera;
            if (output == null || camera == null || !output.TryGetComponent(out BoxCollider box)) return false;

            if (ItemDropPhysics.TryGetPose(camera, new Bounds(box.center, box.size), out Pose pose))
            {
                var item = Instantiate(output, pose.position, pose.rotation);
                item.GetComponent<ShredderOutputPickup>().ThrownBy = this;
                ItemDropPhysics.Launch(item, camera, speed, charge);
            }
            else
            {
                // At arm's length the counter can occupy the normal release position.
                if (!mining.TryAim(out var hit) || hit.distance > 0.9f + box.size.z * 0.5f ||
                    !hit.collider.TryGetComponent(out OreBuyer buyer) || !buyer.isActiveAndEnabled) return false;
                buyer.Accept(this, output.GetComponent<ShredderOutputPickup>(), hit.point);
            }

            if (placement.Hotbar.SelectedItem == EmeraldItem) emeralds--;
            else if (placement.Hotbar.SelectedItem == RubyItem) rubies--;
            else stones--;
            RefreshOutputSlots();
            return true;
        }

        internal void CreditProductSale(ShredderOutputPickup.Kind kind)
        {
            if (HasWon) return;

            int price = kind switch
            {
                ShredderOutputPickup.Kind.Emerald => EmeraldSalePrice,
                ShredderOutputPickup.Kind.Ruby => RubySalePrice,
                _ => StoneSalePrice
            };
            saleBalance += price;
            if (currencyCount != null) currencyCount.SetAmount(saleBalance);

            RefreshOffers();
            if (!movement.IsInConversation && !isOpen)
            {
                market.ShowReceipt(kind, price);
                saleMessageUntil = Time.unscaledTime + 3f;
            }
        }

        internal void SetOpen(bool open)
        {
            if (HasWon) return;

            isOpen = open;
            RefreshOffers();
            market?.SetOpen(open);
            movement.SetShopOpen(open);
        }

        private void RefreshOffers(string feedback = null)
        {
            market?.UpdateShop(saleBalance, ExitPaid, exitFee,
                placement.HasUpgradedMotor, placement.HasShredderInInventory, mining, feedback);
        }

        internal bool TryPayExit()
        {
            if (!isActiveAndEnabled || ExitPaid || HasWon || isOpen || saleBalance < exitFee) return false;

            ExitPaid = true;
            saleBalance -= exitFee;
            if (currencyCount != null) currencyCount.SetAmount(saleBalance);
            RefreshOffers();
            return true;
        }

        internal void Escape()
        {
            if (!isActiveAndEnabled || !ExitPaid || HasWon || !movement.isActiveAndEnabled) return;
            HasWon = true;
            isOpen = false;
            saleMessageUntil = 0f;
            movement.SetShopOpen(true);
            timeScaleBeforeWin = Time.timeScale;
            Time.timeScale = 0f;
            market.ShowWin(exitFee);
        }

        private void RestartRound() => SceneManager.LoadScene(gameObject.scene.buildIndex);

        private void ReturnToMainMenu() => SceneManager.LoadScene("MainMenu");

        private void TryBuy(Upgrade upgrade)
        {
            if (!isOpen) return;
            bool motor = upgrade == Upgrade.Motor;
            if (motor ? placement.HasUpgradedMotor : mining.NextPickaxe == null) return;

            if (motor && !placement.HasShredderInInventory)
            {
                RefreshOffers("Bring einen Schredder im Inventar mit.");
                return;
            }

            if (!motor && !mining.HasPickaxe)
            {
                RefreshOffers("Bring deine Spitzhacke zum Aufrüsten mit.");
                return;
            }

            int price = motor ? MotorPrice : PickaxePrice;
            if (saleBalance < price)
            {
                int missing = price - saleBalance;
                RefreshOffers(missing == 1 ? "Dir fehlt noch eine Münze." : $"Dir fehlen noch {missing} Münzen.");
                return;
            }

            if (motor) placement.UpgradeMotor();
            else if (!mining.TryUpgradePickaxe()) return;
            saleBalance -= price;
            if (currencyCount != null) currencyCount.SetAmount(saleBalance);
            RefreshOffers(motor ? "Der neue Motor läuft!" : $"Deine neue Spitzhacke: {mining.PickaxeName}.");
        }

        private void RefreshOutputSlots()
        {
            var hotbar = placement.Hotbar;
            if (hotbar == null) return;
            hotbar.SetSlot(EmeraldItem, emeraldIcon, emeralds);
            hotbar.SetSlot(StoneItem, stoneIcon, stones);
            hotbar.SetSlot(RubyItem, rubyIcon, rubies);
        }

        private void OnDestroy()
        {
            if (HasWon) Time.timeScale = timeScaleBeforeWin;
            market?.Dispose();
        }

        private void OnDisable()
        {
            if (isOpen) SetOpen(false);
            market?.HideReceipt();
            saleMessageUntil = 0f;
        }
    }
}
