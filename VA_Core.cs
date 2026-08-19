using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using UnityEngine;
using UnityEngine.UI;
using Newtonsoft.Json;
using WebSocketSharp;
using VNyanInterface;

namespace Neo_VNyanArchipelago
{
    public class VA_Core : MonoBehaviour, VNyanInterface.IButtonClickedHandler
    {
        public GameObject windowPrefab;
        private static VA_UI UI;
        private GameObject window;

        private static JObject slotInfoDict = new JObject();
        private static JArray playersDict = new JArray();
        private static Dictionary<string,Dictionary<long, string>> itemDict = new Dictionary<string, Dictionary<long, string>>();
        private static Dictionary<string, Dictionary<long, string>> locationDict = new Dictionary<string, Dictionary<long, string>>();

        private static WebSocketSharp.WebSocket wsClient;

        private static string[] versionArray;
        private static string connectedUser;
        private static string connectedPassword;
        private static int teamSlot;

        private string pluginVersion = "Vnyanchipelago v1.2";

        public static async void WSDisconnect()
        {
            wsClient.Close();
            VNyanInterface.VNyanInterface.VNyanParameter.setVNyanParameterString("VNyanAPusername", "");
        }

        public static async void WSConnect(string address, string name,string version, string password)
        {
            Debug.Log("VNyanAP: Setting up websocket.");
            wsClient = new WebSocketSharp.WebSocket(address);
            wsClient.OnOpen += WSConnected;
            wsClient.OnClose += WSDisconnected;
            wsClient.OnError += WSDisconnected;
            wsClient.OnMessage += WSRecv;
            Debug.Log("VNyanAP: Connecting to server.");
            wsClient.Connect();

            if (UI.wsConnected)
            {
                Debug.Log("VNyanAP: Connected to server.");
                VNyanInterface.VNyanInterface.VNyanParameter.setVNyanParameterString("VNyanAPusername", name);
                connectedUser = name;
                connectedPassword = password;
                versionArray = version.Split('.');

                wsClient.Send($"[{{\"cmd\": \"Connect\", " +
                    $"\"game\": \"\", " +
                    $"\"password\": \"{connectedPassword}\", " +
                    $"\"name\": \"{connectedUser}\", " +
                    $"\"version\": {{\"major\": {versionArray[0]}, \"minor\": {versionArray[1]}, \"build\": {versionArray[2]}, \"class\": \"Version\"}}, " +
                    $"\"tags\": [\"TextOnly\", \"DeathLink\"], " +
                    $"\"items_handling\": 0, " +
                    $"\"uuid\": \"VNyanAP{connectedUser}\"}}]");

                wsClient.Send($"[{{\"cmd\": \"GetDataPackage\", " +
                    $"\"Games\": \"\"}}]");
            }
        }

        static async void WSConnected(object sender, EventArgs args)
        {
            UI.wsConnected = true;
            UI.connectButton.GetComponentInChildren<Text>().text = "Disconnect";
            UI.feedbackText.text = "Connected";
        }

        static async void WSDisconnected(object sender, EventArgs args)
        {
            if (UI.wsConnected)
            {
                bool reconnecting = true;
                while (reconnecting && UI.wsConnected)
                {
                    for (int i = 5; i > 0; i--)
                    {
                        if (!UI.wsConnected) { return; }
                        UI.feedbackText.text = $"Failed to reconnect. Trying again in {i} seconds...";
                        Thread.Sleep(1000);
                    }
                    try
                    {
                        UI.feedbackText.text = "Connection lost. Trying to reconnect...";
                        Thread.Sleep(1000);
                        wsClient.Connect();
                        wsClient.Send($"[{{\"cmd\": \"Connect\", " +
                            $"\"game\": \"\", " +
                            $"\"password\": \"{connectedPassword}\", " +
                            $"\"name\": \"{connectedUser}\", " +
                            $"\"version\": {{\"major\": {versionArray[0]}, \"minor\": {versionArray[1]}, \"build\": {versionArray[2]}, \"class\": \"Version\"}}, " +
                            $"\"tags\": [\"TextOnly\", \"DeathLink\"], " +
                            $"\"items_handling\": 0, " +
                            $"\"uuid\": \"VNyanAP{connectedUser}\"}}]");
                        reconnecting = false;
                    }
                    catch{ }
                }
            }
            else
            {
                UI.feedbackText.text = "Disconnected";
                UI.connectButton.GetComponentInChildren<Text>().text = "Connect";
            }
        }

        static async void WSRecv(object sender, MessageEventArgs args)
        {
            JArray jList = JArray.Parse(args.Data);
            foreach (JObject jObject in jList)
            {
                if (jObject.ContainsKey("cmd"))
                {
                    string payload;
                    string command = jObject["cmd"].ToString();
                    switch (command)
                    {
                        case "Connected":
                            //Gives Slot Info
                            try
                            {
                                slotInfoDict = (JObject)jObject["slot_info"];
                                playersDict = (JArray)jObject["players"];
                                Int32.TryParse(jObject["team"].ToString(), out teamSlot);
                            }
                            catch (Exception ex) { Debug.Log(ex.ToString()); }
                            break;

                        case "DataPackage":
                            //Gives item and location IDs
                            JObject gameData = (JObject)jObject["data"]["games"];
                            foreach (var kvp in gameData)
                            {
                                // Create item lookup dictionary
                                itemDict[kvp.Key] = new Dictionary<long, string>();
                                foreach (var item in (JObject)kvp.Value["item_name_to_id"])
                                {
                                    itemDict[kvp.Key][(long)item.Value] = item.Key;
                                }

                                // Create location lookup dictionary
                                locationDict[kvp.Key] = new Dictionary<long, string>();
                                foreach (var item in (JObject)kvp.Value["location_name_to_id"])
                                {
                                    locationDict[kvp.Key][(long)item.Value] = item.Key;
                                }
                            }

                            break;

                        case "PrintJSON":
                            Dictionary<string, string> CheckInfo = new Dictionary<string, string>();

                            if (!jObject.ContainsKey("type")) 
                            {
                                if (jObject["data"][0]["text"].Contains("has completed all of their games"))
                                {
                                    Int32.TryParse(jObject["data"][0]["text"].ToString().Split(" ")[1][1..], out int teamNumber);
                                    teamNumber--;
                                    CheckInfo["teamID"] = (teamNumber).ToString();

                                    payload = JsonConvert.SerializeObject(CheckInfo);

                                    VNyanInterface.VNyanInterface.VNyanTrigger.callTrigger("VNyanAP_TeamFinish", 0, 0, 0, payload, "", "");
                                    if (teamNumber == teamSlot) { VNyanInterface.VNyanInterface.VNyanTrigger.callTrigger("VNyanAP_UserTeamFinish", 0, 0, 0, payload, "", ""); }
                                    else { VNyanInterface.VNyanInterface.VNyanTrigger.callTrigger("VNyanAP_OpponentTeamFinish", 0, 0, 0, payload, "", ""); }
                                }
                                return; 
                            }

                            switch (jObject["type"].ToString()) 
                            { 
                                case "ItemSend":
                                    try
                                    {
                                        CheckInfo["senderSlot"] = jObject["item"]["player"].ToString();
                                        CheckInfo["senderName"] = slotInfoDict[CheckInfo["senderSlot"]]["name"].ToString();
                                        CheckInfo["receiverSlot"] = jObject["receiving"].ToString();
                                        CheckInfo["receiverName"] = slotInfoDict[CheckInfo["receiverSlot"]]["name"].ToString();
                                        CheckInfo["gameNameSender"] = slotInfoDict[CheckInfo["senderSlot"]]["game"].ToString();
                                        CheckInfo["gameNameReceiver"] = slotInfoDict[CheckInfo["receiverSlot"]]["game"].ToString();
                                        CheckInfo["itemID"] = jObject["item"]["item"].ToString();
                                        CheckInfo["itemName"] = itemDict[CheckInfo["gameNameReceiver"]][int.Parse(CheckInfo["itemID"])];
                                        CheckInfo["locationID"] = jObject["item"]["location"].ToString();
                                        CheckInfo["locationName"] = locationDict[CheckInfo["gameNameSender"]][int.Parse(CheckInfo["locationID"])];
                                        CheckInfo["flag"] = jObject["item"]["flags"].ToString();
                                        CheckInfo["senderTeamID"] = playersDict[jObject["item"]["player"].ToObject<int>() - 1]["team"].ToString();
                                        CheckInfo["receiverTeamID"] = playersDict[jObject["receiving"].ToObject<int>() - 1]["team"].ToString();
                                        // If people ask for slot-in-team info, copy the above two lines and replace ["team"] with ["slot"]

                                        payload = JsonConvert.SerializeObject(CheckInfo);

                                        VNyanInterface.VNyanInterface.VNyanTrigger.callTrigger("VNyanAP_CheckEvent", 0, 0, 0, payload, "", "");
                                        if (CheckInfo["senderName"] == connectedUser) { VNyanInterface.VNyanInterface.VNyanTrigger.callTrigger("VNyanAP_UserSendItem", 0, 0, 0, payload, "", ""); }
                                        if (CheckInfo["receiverName"] == connectedUser) { VNyanInterface.VNyanInterface.VNyanTrigger.callTrigger("VNyanAP_UserReceiveItem", 0, 0, 0, payload, "", ""); }
                                    }
                                    catch (Exception ex) { Debug.Log(ex.ToString()); }
                                    break;
                                case "Goal":
                                    try
                                    {
                                        CheckInfo["playerSlot"] = jObject["slot"].ToString();
                                        CheckInfo["playerName"] = slotInfoDict[CheckInfo["playerSlot"]]["name"].ToString();
                                        CheckInfo["gameName"] = slotInfoDict[CheckInfo["playerSlot"]]["game"].ToString();
                                        CheckInfo["playerTeamID"] = playersDict[jObject["slot"].ToObject<int>() - 1]["team"].ToString();
                                        // If people ask for slot-in-team info, copy the above two lines and replace ["team"] with ["slot"]

                                        payload = JsonConvert.SerializeObject(CheckInfo);

                                        VNyanInterface.VNyanInterface.VNyanTrigger.callTrigger("VNyanAP_GoalEvent", 0, 0, 0, payload, "", "");
                                        if (CheckInfo["playerName"] == connectedUser) { VNyanInterface.VNyanInterface.VNyanTrigger.callTrigger("VNyanAP_UserGoal", 0, 0, 0, payload, "", ""); }                                    }
                                    catch (Exception ex) { Debug.Log(ex.ToString()); }
                                    break;
                                case "Collect":
                                    try
                                    {
                                        CheckInfo["playerSlot"] = jObject["slot"].ToString();
                                        CheckInfo["playerName"] = slotInfoDict[CheckInfo["playerSlot"]]["name"].ToString();
                                        CheckInfo["gameName"] = slotInfoDict[CheckInfo["playerSlot"]]["game"].ToString();
                                        CheckInfo["playerTeamID"] = playersDict[jObject["slot"].ToObject<int>() - 1]["team"].ToString();
                                        // If people ask for slot-in-team info, copy the above two lines and replace ["team"] with ["slot"]

                                        payload = JsonConvert.SerializeObject(CheckInfo);

                                        VNyanInterface.VNyanInterface.VNyanTrigger.callTrigger("VNyanAP_CollectEvent", 0, 0, 0, payload, "", "");
                                        if (CheckInfo["playerName"] == connectedUser) { VNyanInterface.VNyanInterface.VNyanTrigger.callTrigger("VNyanAP_UserCollect", 0, 0, 0, payload, "", ""); }
                                    }
                                    catch (Exception ex) { Debug.Log(ex.ToString()); }
                                    break;
                                case "Release":
                                    try
                                    {
                                        CheckInfo["playerSlot"] = jObject["slot"].ToString();
                                        CheckInfo["playerName"] = slotInfoDict[CheckInfo["playerSlot"]]["name"].ToString();
                                        CheckInfo["gameName"] = slotInfoDict[CheckInfo["playerSlot"]]["game"].ToString();
                                        CheckInfo["playerTeamID"] = playersDict[jObject["slot"].ToObject<int>() - 1]["team"].ToString();
                                        // If people ask for slot-in-team info, copy the above two lines and replace ["team"] with ["slot"]

                                        payload = JsonConvert.SerializeObject(CheckInfo);

                                        VNyanInterface.VNyanInterface.VNyanTrigger.callTrigger("VNyanAP_ReleaseEvent", 0, 0, 0, payload, "", "");
                                        if (CheckInfo["playerName"] == connectedUser) { VNyanInterface.VNyanInterface.VNyanTrigger.callTrigger("VNyanAP_UserRelease", 0, 0, 0, payload, "", ""); }
                                    }
                                    catch (Exception ex) { Debug.Log(ex.ToString()); }
                                    break;
                                case "Part":
                                    try
                                    {
                                        CheckInfo["playerSlot"] = jObject["slot"].ToString();
                                        CheckInfo["playerName"] = slotInfoDict[CheckInfo["playerSlot"]]["name"].ToString();
                                        CheckInfo["gameName"] = slotInfoDict[CheckInfo["playerSlot"]]["game"].ToString();
                                        CheckInfo["playerTeamID"] = playersDict[jObject["slot"].ToObject<int>() - 1]["team"].ToString();
                                        // If people ask for slot-in-team info, copy the above two lines and replace ["team"] with ["slot"]

                                        payload = JsonConvert.SerializeObject(CheckInfo);

                                        VNyanInterface.VNyanInterface.VNyanTrigger.callTrigger("VNyanAP_LeaveEvent", 0, 0, 0, payload, "", "");
                                    }
                                    catch (Exception ex) { Debug.Log(ex.ToString()); }
                                    break;
                            }
                            break;
                        case "Bounced":
                            try
                            {
                                if (jObject.ContainsKey("tags") && jObject["tags"].ToArray().Contains("DeathLink"))
                                {
                                    Dictionary<string, string> DeathLinkInfo = new Dictionary<string, string>();
                                    
                                    DeathLinkInfo["sourceName"] = jObject["data"]["source"].ToString();
                                    DeathLinkInfo["cause"] = jObject["data"]["cause"].ToString();
                                    //TODO Add game, sourceID, sourceTeam

                                    payload = JsonConvert.SerializeObject(DeathLinkInfo);

                                    VNyanInterface.VNyanInterface.VNyanTrigger.callTrigger("VNyanAP_DeathEvent", 0, 0, 0, payload, "", "");
                                }
                            }
                            catch (Exception ex) { Debug.Log(ex.ToString()); }
                            break;
                    }
                }
            }
        }

        public void Awake()
        {
            // Register button to plugins window
            VNyanInterface.VNyanInterface.VNyanUI.registerPluginButton("VNyanchipelago", this);

            // Create a window that will show when the button in plugins window is clicked
            window = (GameObject)VNyanInterface.VNyanInterface.VNyanUI.instantiateUIPrefab(windowPrefab);
            UI = window.GetComponent<VA_UI>();

            // Hide the window by default
            if (window != null)
            {
                window.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, 0);
                window.SetActive(false);
            }

            UI.versionText.text = pluginVersion;
        }
        public void pluginButtonClicked()
        {
            // Flip the visibility of the window when plugin window button is clicked
            if (window != null)
            {
                window.SetActive(!window.activeSelf);
                if (window.activeSelf)
                    window.transform.SetAsLastSibling();
            }
        }
    }
}