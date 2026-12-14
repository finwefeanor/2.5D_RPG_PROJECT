using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ShopKeeperInteraction : MonoBehaviour
{
    private bool isPlayerInRange;
    private bool isShopOpen;
    public ShopUIController shopUIController;
    private ShopManager shopManager;   // on the same Merchant GameObject

    void Start()
    {
        shopManager = GetComponent<ShopManager>();
        // The X button is wired in OpenShop: with several merchants, the open one owns it.
    }

    void OnEnable()
    {
        GameEvents.OnInteractPressed += HandleInteract;
    }

    void OnDisable()
    {
        GameEvents.OnInteractPressed -= HandleInteract;
    }

    private void HandleInteract()
    {
        if (isPlayerInRange)
        {
            ToggleShop();
        }
    }
    

    void Update()
    {
        if (isPlayerInRange && Input.GetKeyDown(KeyCode.E))
        {
            ToggleShop();
        }
    }

    // Wire this to your on-screen Interact Button's OnClick()
    public void OnInteractButtonPressed()
    {
        if (isPlayerInRange)
            ToggleShop();
    }

    private void ToggleShop()
    {
        if (isShopOpen)
            CloseShop();
        else
            OpenShop();
    }

    public void OpenShop()
    {
        var ui = ShopUIRefs.Instance;
        if (ui != null && ui.shopCloseButton != null)
        {
            ui.shopCloseButton.onClick.RemoveAllListeners();
            ui.shopCloseButton.onClick.AddListener(CloseShop);
        }

        shopUIController.OpenShop();
        if (shopManager != null) shopManager.Show();   // this merchant's stock, this merchant's buttons

        isShopOpen = true;
        Debug.Log("Shop opened");
    }

    public void CloseShop()
    {
        shopUIController.CloseShop();
        if (shopManager != null) shopManager.Hide();
        isShopOpen = false;
        Debug.Log("Shop closed");
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            isPlayerInRange = true;
            Debug.Log("Player in range");
        }
    }

    void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            isPlayerInRange = false;
            // Auto close if player walks away while shop is open
            if (isShopOpen) CloseShop();
        }
    }




}