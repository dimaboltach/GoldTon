using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using GoldTon.Network;
using GoldTon.UI;
using GoldTon.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GoldTon.Tests.PlayMode
{
    /// <summary>
    /// Loopback co-op check: a host starts a real TCP listener through NetworkSession, a raw TcpClient joins like a
    /// friend on the LAN, receives the world snapshot + shared state, appears as a remote miner, asks the host to dig
    /// (the host applies the strike and broadcasts the DIG event back), and can leave again cleanly.
    /// </summary>
    public sealed class NetworkCoopPlayTests
    {
        private GameSession _session;
        private NetworkSession _net;
        private TcpClient _tcp;
        private StreamWriter _writer;
        private StreamReader _reader;
        private readonly ConcurrentQueue<string> _lines = new ConcurrentQueue<string>();

        [UnitySetUp]
        public System.Collections.IEnumerator SetUp()
        {
            PlayModeTestUtils.CleanPersistentState();
            SceneManager.LoadScene("Act01_Verkhovye", LoadSceneMode.Single);
            yield return null;
            yield return null;
            yield return null;
            _session = UnityEngine.Object.FindAnyObjectByType<GameSession>();
            _net = _session.Network;
            MenuView menu = UnityEngine.Object.FindAnyObjectByType<MenuView>();
            if (menu != null && menu.CurrentScreen == MenuScreen.Intro)
            {
                menu.CloseScreen();
                yield return null;
            }

            _lines.Clear();
        }

        [UnityTearDown]
        public System.Collections.IEnumerator TearDown()
        {
            try
            {
                _writer?.Dispose();
                _reader?.Dispose();
                _tcp?.Close();
                _net?.Disconnect();
            }
            catch (Exception)
            {
                // ignored
            }

            Time.timeScale = 1f;
            PlayModeTestUtils.CleanPersistentState();
            yield return null;
        }

        private static string F(float value)
        {
            return value.ToString("0.000", CultureInfo.InvariantCulture);
        }

        private static void AssertRendererColor(Renderer renderer, Color expected, string message)
        {
            Assert.That(renderer, Is.Not.Null, message);
            Assert.That(renderer.sharedMaterial, Is.Not.Null, message);
            Color actual = renderer.sharedMaterial.HasProperty("_BaseColor")
                ? renderer.sharedMaterial.GetColor("_BaseColor")
                : renderer.sharedMaterial.color;
            float diff = Mathf.Abs(actual.r - expected.r) + Mathf.Abs(actual.g - expected.g) + Mathf.Abs(actual.b - expected.b);
            Assert.That(diff, Is.LessThan(0.03f), message + " (actual " + actual + ", expected " + expected + ")");
        }

        private static void AssertHandNearGrip(Transform root, Transform toolMount, ToolId tool, bool leftHand, string message)
        {
            Transform arm = root.Find(leftHand ? "LeftArmPivot" : "RightArmPivot");
            Transform hand = arm != null ? arm.Find("Hand") : null;
            Assert.That(hand, Is.Not.Null, message);
            Vector3 gripWorld = toolMount.TransformPoint(NetworkSession.GetToolGripLocal(tool, leftHand));
            Assert.That(Vector3.Distance(hand.position, gripWorld), Is.LessThan(0.085f), message + " (hand " + hand.position + ", grip " + gripWorld + ")");
        }

        [UnityTest]
        public System.Collections.IEnumerator Host_AndLoopbackClient_SyncWorldAvatarDigAndLeave()
        {
            Assert.That(_net, Is.Not.Null, "GameSession owns a NetworkSession component.");
            Assert.That(_net.IsHost, Is.False);
            Assert.That(_net.PlayerCount, Is.EqualTo(1));

            // Start hosting on a free high port (retry a few times if some other process grabbed one).
            bool started = false;
            int port = 0;
            var rng = new System.Random();
            for (int attempt = 0; attempt < 8 && !started; attempt++)
            {
                port = rng.Next(41000, 60000);
                started = _net.StartHost(port);
            }

            Assert.That(started, Is.True, "Host listens on a free TCP port.");
            Assert.That(_net.IsHost, Is.True);
            Assert.That(_net.Status, Does.Contain("Хост"));
            Assert.That(_net.PlayerCount, Is.EqualTo(1));

            // A friend joins over loopback, exactly like a LAN client (same text protocol).
            _tcp = new TcpClient();
            _tcp.Connect(IPAddress.Loopback, port);
            _tcp.NoDelay = true;
            NetworkStream stream = _tcp.GetStream();
            _reader = new StreamReader(stream, Encoding.UTF8);
            _writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
            _ = Task.Run(async () =>
            {
                try
                {
                    string line;
                    while ((line = await _reader.ReadLineAsync()) != null)
                    {
                        _lines.Enqueue(line);
                    }
                }
                catch (Exception)
                {
                    // socket closed by the test
                }
            });

            // Host sends WORLD snapshot (id 1) and shared STATE to the new peer.
            string worldLine = null;
            string stateLine = null;
            float deadline = Time.realtimeSinceStartup + 6f;
            while (Time.realtimeSinceStartup < deadline && (worldLine == null || stateLine == null))
            {
                while (_lines.TryDequeue(out string line))
                {
                    if (line.StartsWith("WORLD|"))
                    {
                        worldLine = line;
                    }
                    else if (line.StartsWith("STATE|"))
                    {
                        stateLine = line;
                    }
                }

                yield return null;
            }

            Assert.That(worldLine, Is.Not.Null, "Host welcomes the client with the world snapshot.");
            string[] worldParts = worldLine.Split('|');
            Assert.That(worldParts[1], Is.EqualTo("1"), "The first client gets player id 1 (host is 0).");
            Assert.That(Convert.FromBase64String(worldParts[2]).Length, Is.GreaterThan(1000), "The snapshot is the real RLE mountain.");
            Assert.That(stateLine, Is.Not.Null, "Host streams the shared co-op state.");
            Assert.That(_net.PlayerCount, Is.EqualTo(2), "Host counts itself and one client.");
            Assert.That(_net.Status, Does.Contain("игроков: 2"));

            // Nickname (v2.23): the client sets its name; host learns it and broadcasts PNAME + a connect feed line.
            _writer.WriteLine("NICK|Вася");
            string pnameLine = null;
            string joinFeedLine = null;
            deadline = Time.realtimeSinceStartup + 4f;
            while (Time.realtimeSinceStartup < deadline && (pnameLine == null || joinFeedLine == null))
            {
                while (_lines.TryDequeue(out string line))
                {
                    if (line.StartsWith("PNAME|1|")) pnameLine = line;
                    else if (line.StartsWith("FEED|")) joinFeedLine = line;
                }

                yield return null;
            }

            Assert.That(pnameLine, Is.EqualTo("PNAME|1|Вася"), "The host broadcasts the client's nickname to everyone.");
            Assert.That(joinFeedLine, Is.EqualTo("FEED|Вася подключился"), "Connect events are broadcast as FEED lines.");
            var roster = _net.GetPlayers();
            Assert.That(roster.Count, Is.EqualTo(2), "The co-op roster lists host and client.");
            Assert.That(roster.Exists(p => p.Name == "Вася" && !p.IsHost), Is.True, "The roster contains the client's nickname.");

            // Character customization (v2.24+): the client sends its look; the host stores it, broadcasts PLOOK and
            // applies it to the remote miner. Format: LOOK|skin|eyes|hairstyle|haircolor|headwear|uniform|backpack.
            _writer.WriteLine("LOOK|2|3|2|4|2|5|7");
            string plookLine = null;
            deadline = Time.realtimeSinceStartup + 4f;
            while (Time.realtimeSinceStartup < deadline && plookLine == null)
            {
                while (_lines.TryDequeue(out string line))
                {
                    if (line.StartsWith("PLOOK|1|")) plookLine = line;
                }

                yield return null;
            }

            Assert.That(plookLine, Is.EqualTo("PLOOK|1|2|3|2|4|2|5|7"), "The host broadcasts the client's character look (including backpack colour) to every peer.");

            // Client announces its miner: the host spawns a visible remote player at that position.
            _writer.WriteLine("P|1|-2.000|0.060|-20.000|45.0|10.0|2|0.50");
            deadline = Time.realtimeSinceStartup + 4f;
            while (Time.realtimeSinceStartup < deadline && _net.RemoteAvatarCount < 1)
            {
                yield return null;
            }

            Assert.That(_net.RemoteAvatarCount, Is.EqualTo(1), "The host sees the connected friend as a remote miner.");
            GameObject remote = GameObject.Find("RemotePlayer_1");
            Assert.That(remote, Is.Not.Null, "Remote avatar object RemotePlayer_1 exists in the world.");
            Assert.That(remote.GetComponentsInChildren<Collider>(true).Length, Is.EqualTo(0), "Remote miners never block digging raycasts.");
            Assert.That(remote.transform.Find("Neck"), Is.Not.Null, "Remote players have a detailed low-poly body (neck, head, ears).");
            Assert.That(remote.transform.Find("Jacket"), Is.Not.Null, "Remote miners wear a work jacket, not the merchant's merchant tunic/apron.");
            Assert.That(remote.transform.Find("Apron"), Is.Null, "Remote players no longer copy the merchant's apron.");
            Assert.That(remote.transform.Find("Necklace"), Is.Null, "Remote players no longer copy the merchant's necklace.");
            Assert.That(remote.transform.Find("Tunic"), Is.Null, "The merchant's tunic silhouette is gone.");
            Assert.That(remote.transform.Find("HeadWrap"), Is.Null, "The merchant's turban/head wrap is gone.");
            Transform leftArmPivot = remote.transform.Find("LeftArmPivot");
            Transform rightArmPivot = remote.transform.Find("RightArmPivot");
            Transform leftLegPivot = remote.transform.Find("LeftLegPivot");
            Transform rightLegPivot = remote.transform.Find("RightLegPivot");
            Assert.That(leftArmPivot, Is.Not.Null);
            Assert.That(rightArmPivot, Is.Not.Null);
            Assert.That(leftLegPivot, Is.Not.Null);
            Assert.That(rightLegPivot, Is.Not.Null);
            Assert.That(leftArmPivot.localScale, Is.EqualTo(Vector3.one), "Arm pivots keep unit scale (0.01 pivots shrank arms and tools 100× in v2.23).");
            Assert.That(rightArmPivot.localScale, Is.EqualTo(Vector3.one));
            Assert.That(leftLegPivot.localScale, Is.EqualTo(Vector3.one), "Leg pivots keep unit scale so legs stay visible.");
            Assert.That(rightLegPivot.localScale, Is.EqualTo(Vector3.one));
            Assert.That(leftArmPivot.Find("Arm").GetComponent<Renderer>().bounds.size.y, Is.GreaterThan(0.3f), "The remote miner has a visible arm, not a microscopic cube.");
            Assert.That(leftLegPivot.Find("Pants").GetComponent<Renderer>().bounds.size.y, Is.GreaterThan(0.7f), "The remote miner has visible legs, not microscopic cubes.");
            Assert.That(leftArmPivot.Find("Hand").GetComponent<Renderer>().bounds.size.y, Is.GreaterThan(0.08f), "Hands keep their real size too.");
            Transform headRoot = remote.transform.Find("HeadRoot");
            Assert.That(headRoot, Is.Not.Null, "HeadRoot groups the detailed face, hairstyles and headwear.");
            Assert.That(headRoot.Find("Nose"), Is.Not.Null, "The detailed face (nose, brows, irises, pupils, mouth) is kept.");
            Assert.That(headRoot.Find("HeadWrap"), Is.Null);
            Assert.That(headRoot.Find("HairStyle_2").gameObject.activeSelf, Is.True, "The client's chosen hairstyle (index 2, ponytail) is shown.");
            Assert.That(headRoot.Find("HairStyle_0").gameObject.activeSelf, Is.False, "Other hairstyles are hidden.");
            Assert.That(headRoot.Find("Headwear_2").gameObject.activeSelf, Is.True, "The client's chosen headwear (index 2, cap) is shown.");
            Assert.That(headRoot.Find("Headwear_1").gameObject.activeSelf, Is.False, "The default hard hat is hidden for this look.");
            AssertRendererColor(headRoot.Find("Head").GetComponent<Renderer>(), CharacterLookCatalog.SkinTones[2], "The remote avatar uses the chosen skin tone.");
            AssertRendererColor(headRoot.Find("IrisL").GetComponent<Renderer>(), CharacterLookCatalog.EyeColors[3], "The remote avatar uses the chosen eye colour.");
            AssertRendererColor(headRoot.Find("HairStyle_2/Top").GetComponent<Renderer>(), CharacterLookCatalog.HairColors[4], "The remote avatar uses the chosen hair colour.");
            AssertRendererColor(remote.transform.Find("Jacket").GetComponent<Renderer>(), CharacterLookCatalog.UniformColors[5], "The remote avatar uses the chosen uniform colour.");
            AssertRendererColor(leftArmPivot.Find("Arm").GetComponent<Renderer>(), CharacterLookCatalog.UniformColors[5], "Sleeves share the uniform colour.");
            Assert.That(headRoot.Find("Headwear_2/Crown").GetComponent<Renderer>(), Is.Not.Null, "The cap crown exists.");
            Transform backpack = remote.transform.Find("Backpack");
            Assert.That(backpack, Is.Not.Null, "Every remote miner carries a backpack.");
            AssertRendererColor(backpack.Find("Pack").GetComponent<Renderer>(), CharacterLookCatalog.BackpackColors[7], "The backpack uses the chosen colour.");
            AssertRendererColor(backpack.Find("Lid").GetComponent<Renderer>(), CharacterLookCatalog.GetBackpackAccent(CharacterLookCatalog.BackpackColors[7]), "The backpack lid uses the lighter accent shade.");
            AssertRendererColor(backpack.Find("StrapL").GetComponent<Renderer>(), CharacterLookCatalog.GetBackpackStrap(CharacterLookCatalog.BackpackColors[7]), "Shoulder straps use the darker shade of the backpack colour.");
            Assert.That(backpack.Find("StrapR"), Is.Not.Null);
            Assert.That(backpack.Find("Pocket"), Is.Not.Null, "The backpack has a front pocket.");
            Vector3 before = remote.transform.position;
            yield return new WaitForSeconds(0.35f);
            Assert.That(Vector3.Distance(remote.transform.position, new Vector3(-2f, 0.06f, -20f)), Is.LessThan(0.6f), "The remote avatar moves toward the position sent by the client.");
            Assert.That(NetworkSession.IsTwoHandedTool(ToolId.Jackhammer), Is.True);
            Assert.That(NetworkSession.IsTwoHandedTool(ToolId.Drill), Is.True);
            Assert.That(NetworkSession.IsTwoHandedTool(ToolId.Pick), Is.False);
            Assert.That(NetworkSession.IsTwoHandedTool(ToolId.Dynamite), Is.False);
            Assert.That(NetworkSession.IsTwoHandedTool(ToolId.Cutter), Is.False);
            Transform toolMount = remote.transform.Find("ToolMount");
            Assert.That(toolMount, Is.Not.Null, "Remote avatar has a posed tool mount.");
            Assert.That(toolMount.Find("Jackhammer"), Is.Not.Null);
            Assert.That(toolMount.Find("Shovel"), Is.Null, "The shovel was removed in v2.23.");
            Assert.That(toolMount.Find("Jackhammer").gameObject.activeSelf, Is.True, "The tool the remote player selected (jackhammer, ToolId 2) is shown.");
            Assert.That(toolMount.Find("Pick").gameObject.activeSelf, Is.False, "A different tool model is hidden.");
            AssertHandNearGrip(remote.transform, toolMount, ToolId.Jackhammer, false, "Right hand grips the jackhammer T-bar.");
            AssertHandNearGrip(remote.transform, toolMount, ToolId.Jackhammer, true, "Left hand also grips the jackhammer T-bar: it is a two-handed tool.");
            _writer.WriteLine("P|1|-1.000|0.060|-19.000|90.0|0.0|1|0.00");
            yield return new WaitForSeconds(0.35f);
            Assert.That(remote.transform.position.x, Is.GreaterThan(before.x - 0.05f), "Avatar follows the client's updates.");
            Assert.That(toolMount.Find("Pick").gameObject.activeSelf, Is.True, "Switching the remote player to the pick shows the pickaxe in their hand.");
            Assert.That(toolMount.Find("Jackhammer").gameObject.activeSelf, Is.False);
            AssertHandNearGrip(remote.transform, toolMount, ToolId.Pick, false, "The pickaxe is held in the right hand.");
            Transform pickShaft = toolMount.Find("Pick/Shaft");
            Assert.That(pickShaft, Is.Not.Null);
            Vector3 pickShaftLocal = remote.transform.InverseTransformDirection(pickShaft.up);
            Assert.That(pickShaftLocal.z, Is.GreaterThan(0.15f), "The pickaxe is tilted forward ready to dig, not held as a vertical staff.");
            Assert.That(Mathf.Abs(pickShaftLocal.x), Is.GreaterThan(0.15f), "The pickaxe shaft is angled out to the right side.");
            Assert.That(pickShaftLocal.y, Is.GreaterThan(0.7f), "The pickaxe head stays raised above the hand in the ready pose.");
            Assert.That(toolMount.Find("Pick/Head").position.y, Is.GreaterThan(toolMount.Find("Pick").position.y + 0.28f), "The pick head is above the grip.");
            Transform pickFreeHand = leftArmPivot.Find("Hand");
            Assert.That(Vector3.Distance(pickFreeHand.position, toolMount.TransformPoint(NetworkSession.GetToolGripLocal(ToolId.Pick, true))), Is.GreaterThan(0.25f), "The pickaxe is one-handed: the left hand is free.");
            _writer.WriteLine("P|1|-1.000|0.060|-19.000|90.0|0.0|4|0.00");
            yield return new WaitForSeconds(0.35f);
            Assert.That(toolMount.Find("Drill").gameObject.activeSelf, Is.True, "Switching the remote player to the drill shows the drill.");
            Assert.That(toolMount.Find("Pick").gameObject.activeSelf, Is.False);
            AssertHandNearGrip(remote.transform, toolMount, ToolId.Drill, false, "Right hand grips the drill rear handle.");
            AssertHandNearGrip(remote.transform, toolMount, ToolId.Drill, true, "Left hand grips the drill side handle: it is a two-handed tool.");
            Assert.That(toolMount.Find("Drill/Bit"), Is.Not.Null, "The drill has a visible bit.");
            var nameplates = new System.Collections.Generic.List<NetworkSession.RemoteAvatarInfo>();
            _net.GetRemoteAvatars(nameplates);
            Assert.That(nameplates.Count, Is.EqualTo(1));
            Assert.That(nameplates[0].Name, Is.EqualTo("Вася"), "The remote avatar carries the nickname for the nameplate above its head.");

            // Changing the host's own look while hosting is pushed to every connected client immediately.
            _net.Look = new CharacterLook { SkinTone = 0, EyeColor = 5, HairStyle = 1, HairColor = 3, Headwear = 5, UniformColor = 7, BackpackColor = 6 };
            string hostLookLine = null;
            deadline = Time.realtimeSinceStartup + 4f;
            while (Time.realtimeSinceStartup < deadline && hostLookLine == null)
            {
                while (_lines.TryDequeue(out string line))
                {
                    if (line.StartsWith("PLOOK|0|")) hostLookLine = line;
                }

                yield return null;
            }

            Assert.That(hostLookLine, Is.EqualTo("PLOOK|0|0|5|1|3|5|7|6"), "Host look changes (including backpack colour) are broadcast to all clients immediately.");

            // Chat: host messages go to every client with the host's nickname; client messages are relayed with the client's name.
            string hostNick = _net.Nickname;
            _session.SendChatMessage("Привет всем");
            string hostChatLine = null;
            deadline = Time.realtimeSinceStartup + 3f;
            while (Time.realtimeSinceStartup < deadline && hostChatLine == null)
            {
                while (_lines.TryDequeue(out string line))
                {
                    if (line.StartsWith("CHAT|0|")) hostChatLine = line;
                }

                yield return null;
            }

            Assert.That(hostChatLine, Is.EqualTo("CHAT|0|" + hostNick + "|Привет всем"), "Host chat is broadcast with the host's nickname.");
            _writer.WriteLine("CHAT|Привет от Васи");
            string clientChatLine = null;
            deadline = Time.realtimeSinceStartup + 3f;
            while (Time.realtimeSinceStartup < deadline && clientChatLine == null)
            {
                while (_lines.TryDequeue(out string line))
                {
                    if (line.StartsWith("CHAT|1|")) clientChatLine = line;
                }

                yield return null;
            }

            Assert.That(clientChatLine, Is.EqualTo("CHAT|1|Вася|Привет от Васи"), "Client chat is relayed to everyone with the sender's nickname.");

            // The client asks the host to dig at the mountain slope. The host applies the strike to its authoritative grid
            // and broadcasts the deterministic DIG event back, so every peer carves the same voxels.
            MountainGrid grid = _session.MtGrid;
            float surface = grid.GetSurfaceY(2.5f, 3.0f);
            Vector3 target = new Vector3(2.5f, surface - 0.25f, 3.0f);
            int blocksBefore = grid.BlocksBroken;
            int hostBackpackBefore = _session.BackpackCount;
            string request = "DIGREQ|" + F(target.x) + "|" + F(target.y) + "|" + F(target.z) + "|0.500|4.000|1|0|0";
            _writer.WriteLine(request);
            string digLine = null;
            deadline = Time.realtimeSinceStartup + 5f;
            while (Time.realtimeSinceStartup < deadline && (digLine == null || grid.BlocksBroken <= blocksBefore))
            {
                while (_lines.TryDequeue(out string line))
                {
                    if (line.StartsWith("DIG|"))
                    {
                        digLine = line;
                    }
                }

                yield return null;
            }

            Assert.That(grid.BlocksBroken, Is.GreaterThan(blocksBefore), "The host applied the client's dig request to the shared mountain.");
            Assert.That(digLine, Is.Not.Null, "The host broadcasts the applied DIG event back to clients.");
            string[] digParts = digLine.Split('|');
            Assert.That(digParts.Length, Is.GreaterThanOrEqualTo(10));
            Assert.That(digParts[1], Is.EqualTo("1"), "The DIG event is addressed to client #1 (its own backpack receives the ore).");
            Assert.That(float.Parse(digParts[3], CultureInfo.InvariantCulture), Is.EqualTo(target.y).Within(0.01f));

            // The shared backpack/progress changed on the host and the updated STATE is streamed to the client.
            bool gotUpdatedState = false;
            deadline = Time.realtimeSinceStartup + 3f;
            while (Time.realtimeSinceStartup < deadline && !gotUpdatedState)
            {
                while (_lines.TryDequeue(out string line))
                {
                    if (line.StartsWith("STATE|"))
                    {
                        gotUpdatedState = true;
                    }
                }

                yield return null;
            }

            Assert.That(gotUpdatedState, Is.True, "Host keeps streaming the updated shared state (gold kg, money, upgrades).");
            Assert.That(_session.BackpackCount, Is.EqualTo(hostBackpackBefore), "Ore from the client's strike goes to the client's own backpack, not the host's.");

            // The client crushes its own backpack locally and reports the result (CRUSH): the host credits shared gold/coins.
            long goldBeforeCrush = _session.TotalGoldDg;
            long coinsBeforeCrush = _session.Coins;
            long shippedBeforeCrush = _session.ShippedGoldDg;
            _writer.WriteLine("CRUSH|12|2000");
            string truckAfterCrush = null;
            deadline = Time.realtimeSinceStartup + 4f;
            while (Time.realtimeSinceStartup < deadline && (_session.ShippedGoldDg < shippedBeforeCrush + 2000L || truckAfterCrush == null))
            {
                while (_lines.TryDequeue(out string line))
                {
                    if (line == "TRUCK")
                    {
                        truckAfterCrush = line;
                    }
                }

                yield return null;
            }

            Assert.That(_session.ShippedGoldDg, Is.GreaterThanOrEqualTo(shippedBeforeCrush + 2000L), "A client's crushed gold is credited to the shared shipped total.");
            Assert.That(_session.TotalGoldDg, Is.GreaterThanOrEqualTo(goldBeforeCrush + 2000L));
            Assert.That(_session.Coins, Is.GreaterThanOrEqualTo(coinsBeforeCrush + 200L), "Crushing 2 000 dg pays 200 shared coins.");
            Assert.That(truckAfterCrush, Is.EqualTo("TRUCK"), "The host dispatches the global truck (TRUCK) when a client crushes ore, so every player sees it leave.");

            // Global crusher / truck animation (v2.22): the host's own crush broadcasts CRUSHFX, and finishing it broadcasts TRUCK.
            _session.QaAddOre(8, 800L);
            Assert.That(_session.TryStartCrushing(), Is.True, "The host starts crushing its own ore.");
            string crushFxLine = null;
            deadline = Time.realtimeSinceStartup + 4f;
            while (Time.realtimeSinceStartup < deadline && crushFxLine == null)
            {
                while (_lines.TryDequeue(out string line))
                {
                    if (line.StartsWith("CRUSHFX|"))
                    {
                        crushFxLine = line;
                    }
                }

                yield return null;
            }

            Assert.That(_session.Yard.IsCrushing, Is.True, "The host plays the crusher animation locally.");
            Assert.That(crushFxLine, Is.Not.Null, "The host broadcasts CRUSHFX so every client sees the same crusher animation.");
            _session.FinishCrushingImmediately();
            string truckAfterHostCrush = null;
            deadline = Time.realtimeSinceStartup + 4f;
            while (Time.realtimeSinceStartup < deadline && truckAfterHostCrush == null)
            {
                while (_lines.TryDequeue(out string line))
                {
                    if (line == "TRUCK")
                    {
                        truckAfterHostCrush = line;
                    }
                }

                yield return null;
            }

            Assert.That(truckAfterHostCrush, Is.EqualTo("TRUCK"), "The host broadcasts TRUCK when its own crushed gold is shipped.");

            // A nugget collected by the client credits the SHARED wallet and XP for everyone (not only the host/client).
            long coinsBeforePickup = _session.Coins;
            long goldBeforePickup = _session.TotalGoldDg;
            int xpBeforePickup = _session.Progression.Xp;
            _writer.WriteLine("PICKUP|0|0");
            deadline = Time.realtimeSinceStartup + 4f;
            while (Time.realtimeSinceStartup < deadline && !_session.Nuggets[0].IsCollected)
            {
                yield return null;
            }

            Assert.That(_session.Nuggets[0].IsCollected, Is.True, "The host applies a client's nugget pickup.");
            Assert.That(_session.Coins, Is.GreaterThan(coinsBeforePickup), "A partner's nugget adds coins to the shared wallet.");
            Assert.That(_session.TotalGoldDg, Is.GreaterThan(goldBeforePickup), "A partner's nugget adds gold to the shared total.");
            Assert.That(_session.Progression.Xp, Is.GreaterThan(xpBeforePickup), "A partner's pickup grants shared XP.");

            // Purchases and skills are shared too: requests sent by a client are applied on the host and broadcast via STATE.
            int pickLevelBefore = _session.Progression.GetUpgradeLevel(0);
            _writer.WriteLine("BUY|0");
            deadline = Time.realtimeSinceStartup + 4f;
            while (Time.realtimeSinceStartup < deadline && _session.Progression.GetUpgradeLevel(0) == pickLevelBefore)
            {
                yield return null;
            }

            Assert.That(_session.Progression.GetUpgradeLevel(0), Is.EqualTo(pickLevelBefore + 1), "A client's BUY request upgrades the shared card on the host.");

            _session.Progression.AddXp(3000);
            yield return null;
            Assert.That(_session.Progression.FreePoints, Is.GreaterThan(0), "The host has a shared skill point to invest.");
            int skillRankBefore = _session.Progression.GetSkillRank(0);
            int freeBefore = _session.Progression.FreePoints;
            _writer.WriteLine("INVEST|0");
            deadline = Time.realtimeSinceStartup + 4f;
            while (Time.realtimeSinceStartup < deadline && _session.Progression.GetSkillRank(0) == skillRankBefore)
            {
                yield return null;
            }

            Assert.That(_session.Progression.GetSkillRank(0), Is.EqualTo(skillRankBefore + 1), "A client's INVEST request upgrades a shared skill on the host.");
            Assert.That(_session.Progression.FreePoints, Is.EqualTo(freeBefore - 1), "The shared skill point is spent for everyone.");

            // First tool use by a client grants its +30 XP to the shared progression once.
            int xpBeforeFirstUse = _session.Progression.Xp;
            _writer.WriteLine("FIRSTUSE|0");
            deadline = Time.realtimeSinceStartup + 4f;
            while (Time.realtimeSinceStartup < deadline && _session.Progression.Xp == xpBeforeFirstUse)
            {
                yield return null;
            }

            Assert.That(_session.Progression.Xp, Is.GreaterThan(xpBeforeFirstUse), "A client's first tool use grants shared XP.");

            // Shared dynamite: a charge placed on the host is broadcast as DYNAMITE so every client sees it during its fuse.
            GameObject hostCharge = _session.SpawnDynamiteCharge(new Vector3(3f, 1f, -5f));
            Assert.That(hostCharge, Is.Not.Null, "The host spawns its local dynamite charge.");
            string dynamiteLine = null;
            deadline = Time.realtimeSinceStartup + 4f;
            while (Time.realtimeSinceStartup < deadline && dynamiteLine == null)
            {
                while (_lines.TryDequeue(out string line))
                {
                    if (line.StartsWith("DYNAMITE|")) dynamiteLine = line;
                }

                yield return null;
            }

            Assert.That(dynamiteLine, Is.Not.Null, "The host broadcasts DYNAMITE so clients see the placed charge.");
            Assert.That(dynamiteLine, Is.EqualTo("DYNAMITE|3.000|1.000|-5.000|0.000|1.000|0.000"), "DYNAMITE also carries the surface normal so the bundle lies on the surface for everyone.");
            UnityEngine.Object.Destroy(hostCharge);

            // Shared torches and ladders: a client's placement request spawns on the host and is broadcast to every peer.
            _writer.WriteLine("TORCHREQ|6.000|0.050|20.000|0.000|1.000|0.000");
            _writer.WriteLine("LADDERREQ|0.940|0.020|-21.500|-1.000|0.000|0.000");
            string weatherClearLine = null;
            string torchLine = null;
            string ladderLine = null;
            deadline = Time.realtimeSinceStartup + 5f;
            while (Time.realtimeSinceStartup < deadline && (torchLine == null || ladderLine == null || weatherClearLine == null))
            {
                while (_lines.TryDequeue(out string line))
                {
                    if (line.StartsWith("WEATHER|0|")) weatherClearLine = line;
                    else if (line.StartsWith("TORCH|")) torchLine = line;
                    else if (line.StartsWith("LADDER|")) ladderLine = line;
                }

                yield return null;
            }

            Assert.That(_session.TorchCount, Is.EqualTo(1), "A client's TORCHREQ places the torch on the host.");
            Assert.That(_session.LadderCount, Is.EqualTo(1), "A client's LADDERREQ places the ladder on the host.");
            Assert.That(torchLine, Is.Not.Null, "The host broadcasts TORCH so every player sees the torch.");
            Assert.That(torchLine.StartsWith("TORCH|1|"), Is.True, "TORCH carries the owner id (1) of the client that placed it.");
            Assert.That(ladderLine, Is.Not.Null, "The host broadcasts LADDER so every player sees the ladder.");
            Assert.That(ladderLine.StartsWith("LADDER|1|"), Is.True, "LADDER carries the owner id (1) of the client that placed it.");
            Assert.That(_session.CountOwnedTorches(1), Is.EqualTo(1), "The client's torch counts against the client's own quota.");
            Assert.That(_session.CountOwnedLadders(1), Is.EqualTo(1), "The client's ladder counts against the client's own quota.");
            Assert.That(_session.TorchRemaining, Is.EqualTo(10), "A client's torch does not consume the host's personal quota.");
            Assert.That(_session.LadderRemaining, Is.EqualTo(5), "A client's ladder does not consume the host's personal quota.");
            Assert.That(weatherClearLine, Is.Not.Null, "The host streams the global weather, time of day and snow cover.");

            // Removal is shared too: a client asks the host to delete the aimed torch/ladder, the host removes it and
            // broadcasts TORCHGONE / LADDERGONE so every player removes the same object.
            _writer.WriteLine("DELTORCH|6.000|0.050|20.000");
            _writer.WriteLine("DELLADDER|0.940|0.020|-21.500");
            bool gotTorchGone = false;
            bool gotLadderGone = false;
            deadline = Time.realtimeSinceStartup + 4f;
            while (Time.realtimeSinceStartup < deadline && (!gotTorchGone || !gotLadderGone || _session.TorchCount > 0 || _session.LadderCount > 0))
            {
                while (_lines.TryDequeue(out string line))
                {
                    if (line.StartsWith("TORCHGONE|")) gotTorchGone = true;
                    else if (line.StartsWith("LADDERGONE|")) gotLadderGone = true;
                }

                yield return null;
            }

            Assert.That(_session.TorchCount, Is.EqualTo(0), "A client's DELTORCH request removes the shared torch on the host.");
            Assert.That(_session.LadderCount, Is.EqualTo(0), "A client's DELLADDER request removes the shared ladder on the host.");
            Assert.That(gotTorchGone, Is.True, "The host broadcasts TORCHGONE so every player removes the torch.");
            Assert.That(gotLadderGone, Is.True, "The host broadcasts LADDERGONE so every player removes the ladder.");
            Assert.That(_session.CountOwnedTorches(1), Is.EqualTo(0), "Removing a client's torch frees its quota.");
            Assert.That(_session.CountOwnedLadders(1), Is.EqualTo(0), "Removing a client's ladder frees its quota.");
            Assert.That(_session.TorchRemaining, Is.EqualTo(10));

            // Per-player torch quota on the host validator: client #1 may place 10 torches, the 11th is rejected.
            for (int i = 0; i < 10; i++)
            {
                _session.NetHostHandleTorchRequest(1, new Vector3(9f + (i * 3f), 0.05f, 20f), Vector3.up);
            }

            Assert.That(_session.TorchCount, Is.EqualTo(10), "Client #1 can place 10 torches.");
            Assert.That(_session.CountOwnedTorches(1), Is.EqualTo(10), "All 10 are owned by client #1.");
            Assert.That(_session.CountOwnedTorches(0), Is.EqualTo(0), "The host's own quota is untouched.");
            _session.NetHostHandleTorchRequest(1, new Vector3(40f, 0.05f, 20f), Vector3.up);
            Assert.That(_session.TorchCount, Is.EqualTo(10), "An 11th torch for the same client is rejected even though it is far from the others.");
            Assert.That(_session.TorchRemaining, Is.EqualTo(10), "The host still has its full personal quota of 10 torches.");

            // Global weather: a client's WEATHERCYCLE request changes the host's weather and is broadcast to everyone.
            _writer.WriteLine("WEATHERCYCLE");
            deadline = Time.realtimeSinceStartup + 4f;
            while (Time.realtimeSinceStartup < deadline && _session.Weather.Weather != GoldTon.World.WeatherKind.Cloudy)
            {
                yield return null;
            }

            Assert.That(_session.Weather.Weather, Is.EqualTo(GoldTon.World.WeatherKind.Cloudy), "A client's T request cycles the global weather on the host.");
            bool gotCloudyBroadcast = false;
            deadline = Time.realtimeSinceStartup + 3f;
            while (Time.realtimeSinceStartup < deadline && !gotCloudyBroadcast)
            {
                while (_lines.TryDequeue(out string line))
                {
                    if (line.StartsWith("WEATHER|1|")) gotCloudyBroadcast = true;
                }

                yield return null;
            }

            Assert.That(gotCloudyBroadcast, Is.True, "The changed global weather is broadcast to every client.");

            // God's mid-game visit and mountain restore are global: GODVISIT opens the screen on clients, MOUNTAINRESTORE rebuilds the mountain.
            Assert.That(_session.TryCollectArtifact(_session.Artifacts[0]), Is.True, "Collect finding 0 before the God restore.");
            _session.QaTriggerGodVisit();
            string godVisitLine = null;
            deadline = Time.realtimeSinceStartup + 4f;
            while (Time.realtimeSinceStartup < deadline && godVisitLine == null)
            {
                while (_lines.TryDequeue(out string line))
                {
                    if (line == "GODVISIT") godVisitLine = line;
                }

                yield return null;
            }

            Assert.That(godVisitLine, Is.EqualTo("GODVISIT"), "The host announces God's visit to every client.");
            Assert.That(_session.CompleteGodRestore(), Is.True, "Host accepts God's restore.");
            string restoreLine = null;
            deadline = Time.realtimeSinceStartup + 4f;
            while (Time.realtimeSinceStartup < deadline && restoreLine == null)
            {
                while (_lines.TryDequeue(out string line))
                {
                    if (line.StartsWith("MOUNTAINRESTORE|")) restoreLine = line;
                }

                yield return null;
            }

            Assert.That(restoreLine, Is.Not.Null, "The host broadcasts MOUNTAINRESTORE so clients rebuild the fresh mountain too.");
            Assert.That(restoreLine.StartsWith("MOUNTAINRESTORE|" + MountainGrid.DefaultSeed + "|0"), Is.True);
            Assert.That(_session.Artifacts[0].IsCollected, Is.True, "Collected findings stay collected after the God restore.");

            // The client leaves: host removes the peer and its avatar, and can host again later.
            string leaveFeedLocal = null;
            _session.CoopFeedReceived += text => { if (text == "Вася отключился") leaveFeedLocal = text; };
            _writer.Dispose();
            _reader.Dispose();
            _tcp.Close();
            deadline = Time.realtimeSinceStartup + 5f;
            while (Time.realtimeSinceStartup < deadline && (_net.PlayerCount > 1 || _net.RemoteAvatarCount > 0 || leaveFeedLocal == null))
            {
                yield return null;
            }

            Assert.That(leaveFeedLocal, Is.EqualTo("Вася отключился"), "The host shows a disconnect feed line for the leaving player.");
            Assert.That(_net.PlayerCount, Is.EqualTo(1), "Disconnected peer is removed from the player count.");
            Assert.That(_net.RemoteAvatarCount, Is.EqualTo(0), "The remote miner disappears when the friend leaves.");
            yield return null;
            Assert.That(GameObject.Find("RemotePlayer_1"), Is.Null);

            _net.Disconnect();
            Assert.That(_net.IsHost, Is.False);
            Assert.That(_net.IsConnected, Is.False);
            Assert.That(_net.Status, Is.EqualTo("Не подключено"));
        }

        [UnityTest]
        public System.Collections.IEnumerator CoopClient_AppliesHostStateSnapshot_AndSendsRequests()
        {
            // Simulate what a connected client does with the host's STATE payload and verify the UI-facing state mirrors it.
            var fields = new System.Collections.Generic.List<string>
            {
                "123450", "6789", "450000", "37", "1234", "2600", "7", "6", "2", "1000", "3", "7",
                "42", "12345", "3", "1", "2", "25", "6", "0"
            };
            // 14 upgrade cards (v2.23 layout): pick = 2, jackhammer = 1, jump = 0, run = 0.
            fields.AddRange(new[] { "2", "1", "0", "0", "0", "0", "0", "0", "0", "0", "0", "0", "0", "1" });
            // 15 skill ranks: Хват = 1, crown of the «Руки» branch (index 4) = 1.
            fields.AddRange(new[] { "1", "0", "0", "0", "1", "0", "0", "0", "0", "0", "0", "0", "0", "0", "0" });
            fields.AddRange(new[] { "1", "0", "0" }); // godRestored, finaleSeen, crushing
            fields.AddRange(new[] { "4", "1", "0" }); // dynamiteCharges, artifactMask (finding 0), nuggetMask
            string payload = string.Join("|", fields);
            // Client's own backpack must stay local (the host's STATE backpack fields 37/1234 are ignored).
            _session.QaAddOre(4, 500L);
            _session.NetApplyState(payload);
            Assert.That(_session.TotalGoldDg, Is.EqualTo(123450L), "Gold total is mirrored in dg (12,345 kg).");
            Assert.That(_session.Coins, Is.EqualTo(6789L), "Money is mirrored separately from gold.");
            Assert.That(_session.ShippedGoldDg, Is.EqualTo(450000L));
            Assert.That(_session.BackpackCount, Is.EqualTo(4), "The client's own backpack is local and is not overwritten by the host's STATE.");
            Assert.That(_session.BackpackGoldDg, Is.EqualTo(500L), "The client's own backpack ore value stays local.");
            Assert.That(_session.Progression.Level, Is.EqualTo(7));
            Assert.That(_session.Progression.GetUpgradeLevel(0), Is.EqualTo(2));
            Assert.That(_session.Progression.GetUpgradeLevel(1), Is.EqualTo(1));
            Assert.That(_session.Progression.GetUpgradeLevel(13), Is.EqualTo(1), "14-card layout: the sense card index stays aligned.");
            Assert.That(_session.DynamiteCharges, Is.EqualTo(4), "Shared dynamite charges are mirrored from the host.");
            Assert.That(_session.Artifacts[0].IsCollected, Is.True, "Shared collected findings are mirrored from the host.");
            Assert.That(_session.Progression.PickPowerBp, Is.EqualTo(2800), "Finding 0 adds +8 % pick power on top of the 2 pick card levels.");
            Assert.That(_session.Progression.GetSkillRank(4), Is.EqualTo(1), "Crown learned on the host is mirrored on the client (skills parsed after 14 upgrade cards).");
            Assert.That(_session.GodRestored, Is.True, "Flags are parsed after 14 upgrade cards and 15 skills.");
            Assert.That(_session.FinaleSeen, Is.False);
            Assert.That(_session.Goals.ActiveIndex, Is.EqualTo(3));
            Assert.That(_session.Goals.IsCompleted(0) && _session.Goals.IsCompleted(1) && _session.Goals.IsCompleted(2), Is.True);
            Assert.That(_session.Goals.IsCompleted(3), Is.False);
            yield return null;
        }
    }
}
