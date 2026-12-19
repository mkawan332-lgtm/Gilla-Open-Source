// Purchases for the flat-screen build: everything is bought with in-game coins through
// the server (GillaCloud.BuyAddon). The Meta Quest store (Oculus.Platform.IAP) was
// removed along with the Quest SDK - the coin table below is the same one the server
// uses, and the server is what decides whether a buy goes through.
using System;
using System.Collections.Generic;
using UnityEngine;

public static class GillaPurchases
{
    public enum Result
    {
        Bought = 0,
        Cancelled = 1,
        Failed = 2
    }

    // Coin prices for the add-ons the original sold for real money through Meta's store.
    public static int CoinPrice(string sku)
    {
        switch (sku)
        {
            case "gilla_size_menu": return 2500;
            case "gilla_punch_menu": return 2500;
            case "gilla_op_menu": return 5000;
            case "gilla_bundle_og": return 5000;
            case "gilla_bundle_vip": return 10000;
        }
        return -1;
    }

    public const string SizeSku = "gilla_size_menu";
    public const string OpSku = "gilla_op_menu";
    public const string PunchSku = "gilla_punch_menu";
    private static string busySku;
    private static float busySince;
    private static float backAt = -1f;
    private const float AnswerWithin = 8;
    private const float LongestCheckout = 180;

    public static bool Busy
    {
        get
        {
            Unstick();
            return busySku != null;
        }
    }

    public static bool XpBoost
    {
        get
        {
            for (int i = 0; i < CosmeticCatalog.BundleCount; i++)
            {
                var bundle = CosmeticCatalog.BundleAt(i);
                if (bundle.xpBoost && Coins.OwnsName(bundle.sku))
                {
                    return true;
                }
            }
            return false;
        }
    }

    public static string[] Skus()
    {
        List<string> list = new List<string>();
        list.Add(SizeSku);
        list.Add(OpSku);
        list.Add(PunchSku);
        for (int i = 0; i < CosmeticCatalog.BundleCount; i++)
        {
            if (!string.IsNullOrEmpty(CosmeticCatalog.BundleAt(i).sku))
            {
                list.Add(CosmeticCatalog.BundleAt(i).sku);
            }
        }
        return list.ToArray();
    }

    private static void Unstick()
    {
        if (busySku != null)
        {
            float now = Time.unscaledTime;
            float since = backAt >= 0f ? backAt : busySince;
            float limit = backAt >= 0f ? AnswerWithin : LongestCheckout;
            if (limit < now - since)
            {
                string sku = busySku;
                busySku = null;
                Debug.LogWarning("[GillaPurchases] no answer for " + sku + ": asking the server what's been bought");
                GillaCloud.RedeemPurchases(sku);
            }
        }
    }

    private static void OnFocus(bool focused)
    {
        if (busySku != null)
        {
            backAt = focused ? Time.unscaledTime : -1f;
        }
    }

    [RuntimeInitializeOnLoadMethod((RuntimeInitializeLoadType)4)]
    private static void Forget()
    {
        busySku = null;
        backAt = -1f;
        UnityEngine.Application.focusChanged -= OnFocus;
        UnityEngine.Application.focusChanged += OnFocus;
    }

    public static string PriceOf(string sku)
    {
        // No Meta store: the price is in coins.
        if (!string.IsNullOrEmpty(sku))
        {
            int coins = CoinPrice(sku);
            return coins > 0 ? coins.ToString("N0") + " COINS" : null;
        }
        return null;
    }

    public static void FetchPrices()
    {
        // Prices come from the coin table above; there is no store to ask.
    }

    public static void Buy(string sku, Action<Result> done)
    {
        if (Busy)
        {
            return;
        }
        int coins = CoinPrice(sku);
        if (coins > 0 && Coins.Balance >= coins && GillaCloud.SignedIn)
        {
            busySku = sku;
            busySince = Time.unscaledTime;
            backAt = Time.unscaledTime;
            GillaCloud.BuyAddon(sku, ok =>
            {
                if (busySku == sku)
                {
                    busySku = null;
                }
                Debug.Log("[GillaPurchases] " + sku + (ok ? " bought with coins" : " wasn't bought"));
                if (done != null)
                {
                    done(ok ? Result.Bought : Result.Failed);
                }
            });
            return;
        }
        if (done != null)
        {
            done(Result.Failed);
        }
    }

    public static void RedeemOwned()
    {
        // Ownership lives on the server (PlayFab CloudScript); nothing to redeem here.
    }
}
