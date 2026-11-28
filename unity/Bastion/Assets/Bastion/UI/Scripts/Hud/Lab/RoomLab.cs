using System.Collections.Generic;
using Bastion.Net;
using Bastion.UI.Start;
using UnityEngine;
using UnityEngine.UIElements;

namespace Bastion.UI.Hud
{
    /// <summary>
    /// The room menu with a made-up room, for captures without a network (HudShots.Room): Arturo hosting and in, Ana
    /// still to come. BASTION_SALA: «campana», a game saved (chapter 1, row 3, Medio); «pregunta», its «Nueva partida» (the
    /// level). BASTION_SALA_DOS=1: Ana in too, in her colour; BASTION_SALA_ANA=1, seen
    /// from Ana's app (her seat, not hosting); BASTION_SALA_NIVEL: the saved game's level (LevelIds). BASTION_SALA_APARTE=1:
    /// the campaign of before set aside, its line. BASTION_SALA_MOTIVO=vpn|cortafuegos: why Ana may not find the game, as
    /// Red's HostNotice says it. (No addresses, router nor key since the 0.14.17.)
    /// </summary>
    [RequireComponent(typeof(RoomMenu))]
    public sealed class RoomLab : MonoBehaviour
    {
        void Start()
        {
            var room = new RoomMessage
            {
                Phase = RoomPhases.Lobby,
                Players = new List<PlayerInfo> { new PlayerInfo { Slot = 0, Name = "Arturo", Color = "#a78bfa", Connected = true } },
            };
            var which = System.Environment.GetEnvironmentVariable("BASTION_SALA") ?? "";
            var level = System.Environment.GetEnvironmentVariable("BASTION_SALA_NIVEL");
            if (which == "campana" || which == "pregunta" || System.Environment.GetEnvironmentVariable("BASTION_SALA_GUARDADA") == "1")
                room.SavedCampaign = new SavedCampaign { Chapter = 1, Row = 3, Soldiers = 4, Supplies = 245, NodesPlayed = 7, GameLevel = string.IsNullOrEmpty(level) ? Bastion.Engine.LevelIds.Medium : level };
            var two = System.Environment.GetEnvironmentVariable("BASTION_SALA_DOS") == "1";
            var ana = System.Environment.GetEnvironmentVariable("BASTION_SALA_ANA") == "1";
            if (two || ana) room.Players.Add(new PlayerInfo { Slot = 1, Name = "Ana", Color = "#f59e0b", Connected = true });
            // BASTION_SALA_APARTE=1: the campaign of before the runs set aside (Red's room, 16/11), its line under the choices.
            if (System.Environment.GetEnvironmentVariable("BASTION_SALA_APARTE") == "1") room.SetAside = "save.antes-de-las-runs.json";
            // («partidas»: the host's «Continuar», Multijugador's saved games, three made up.)
            List<SavedGame> games = null;
            if (which == "partidas" || which == "campana")
            {
                var now = System.DateTime.Now;
                games = new List<SavedGame>
                {
                    new SavedGame { Id = "partida-3", Together = true, Number = 3, Players = { "Arturo", "Ana" }, Played = now.AddHours(-3), Campaign = new SavedCampaign { Chapter = 1 } },
                    new SavedGame { Id = "partida-2", Together = true, Number = 2, Name = "La del camping", Players = { "Arturo", "Ana" }, Played = now.AddDays(-1), Campaign = new SavedCampaign { Chapter = 1 } },
                    new SavedGame { Id = "partida-1", Together = true, Number = 1, Players = { "Arturo" }, Played = now.AddDays(-9), Campaign = new SavedCampaign { Chapter = 1 } },
                };
            }
            var page = which == "pregunta" ? "new" : which == "partidas" ? "saves" : "main";
            var notice = System.Environment.GetEnvironmentVariable("BASTION_SALA_MOTIVO") switch
            {
                "vpn" => Bastion.Engine.Lore.JoinText.Vpn,
                "cortafuegos" => Bastion.Engine.Lore.JoinText.FirewallMac("0.14.17"),
                _ => null,
            };
            GetComponent<RoomMenu>().Preview(room, !ana, page, ana ? 1 : 0, notice, games);
        }
    }
}
