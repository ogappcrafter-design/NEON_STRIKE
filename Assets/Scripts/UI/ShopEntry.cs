// Assets/Scripts/UI/ShopEntry.cs
// Neon Strike — SHOP ENTRY
// One row in the shop list: icon, name, cost, buy/sell buttons. Forwards clicks
// to callbacks supplied by ShopUIController (which sends the ServerRpc).
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;

public class ShopEntry : MonoBehaviour
{
    public Image icon;
    public TMP_Text nameText;
    public TMP_Text costText;
    public Button buyButton;
    public Button sellButton;

    private string itemID;

    public void Bind(ItemData item, Action<string> onBuy, Action<string> onSell)
    {
        itemID = item.itemID;
        if (icon != null) icon.sprite = item.icon;
        if (nameText != null) nameText.text = item.displayName;
        if (costText != null) { costText.text = item.cost.ToString(); costText.color = NeonPalette.Gold; }

        if (buyButton != null)
        {
            buyButton.onClick.RemoveAllListeners();
            buyButton.onClick.AddListener(() => onBuy?.Invoke(itemID));
        }
        if (sellButton != null)
        {
            sellButton.onClick.RemoveAllListeners();
            sellButton.onClick.AddListener(() => onSell?.Invoke(itemID));
        }
    }
}
