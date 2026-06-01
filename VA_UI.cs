using System;
using System.IO;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace Neo_VNyanArchipelago
{
    public class VA_UI : MonoBehaviour
    {
        public InputField addressField;
        public InputField nameField;
        public InputField passwordField;
        public InputField archVersionField;
        public Button connectButton;
        public Button saveButton;
        public Button loadButton;
        public Button closeButton;
        public Text feedbackText;
        public Text versionText;

        [HideInInspector]
        public bool wsConnected = false;

        private Dictionary<string,string> settings = new Dictionary<string, string> { { "apVersion", "0.6.7" } };
        private string apPassword = "";

        public void OnButtonPress()
        {
            if (wsConnected)
            {
                wsConnected = false;
                VA_Core.WSDisconnect();
            }
            else
            {
                VA_Core.WSConnect(settings["apAddress"], settings["apName"], settings["apVersion"], apPassword);
            }
        }

        public void Start()
        {
            addressField.onEndEdit.AddListener((v) =>
            { settings["apAddress"] = v; } );

            nameField.onEndEdit.AddListener((v) =>
            { settings["apName"] = v; } );

            passwordField.onEndEdit.AddListener((v) =>
            { apPassword = v; } );

            archVersionField.onEndEdit.AddListener((v) =>
            { settings["apVersion"] = v; } );
        }

        public void OnCloseButtonPress()
        {
            this.gameObject.SetActive(false);
        }

        public void OnSaveButtonPress()
        {
            VNyanInterface.VNyanInterface.VNyanSettings.saveSettings($"{VNyanInterface.VNyanInterface.VNyanSettings.getProfilePath()}\\VNyanArch.json", settings);
        }

        public void OnLoadButtonPress()
        {
            settings = VNyanInterface.VNyanInterface.VNyanSettings.loadSettings($"{VNyanInterface.VNyanInterface.VNyanSettings.getProfilePath()}\\VNyanArch.json");
            addressField.text = settings["apAddress"];
            nameField.text = settings["apName"];
            archVersionField.text = settings["apVersion"];
        }
    }
}
