using System.Collections.Generic;
using SWLOR.Game.Server.Enumeration;
using SWLOR.Game.Server.Service;
using SWLOR.Game.Server.Service.ChatCommandService;
using SWLOR.Game.Server.Service.GuiService;

namespace SWLOR.Game.Server.Feature.ChatCommandDefinition
{
    public class DiceChatCommand: IChatCommandListDefinition
    {
        private const int MAX_RANGE = 9000;

        public Dictionary<string, ChatCommandDetail> BuildChatCommands()
        {
            var builder = new ChatCommandBuilder();

            builder.Create("dice")
                .Description("Opens the dice bag menu.")
                .Permissions(AuthorizationLevel.All)
                .Action((user, target, location, args) =>
                {
                    var player = user;
                    var uiTarget = OBJECT_INVALID;
                    if (GetIsDMPossessed(player))
                    {
                        uiTarget = player;
                        player = GetMaster(player);
                    }

                    Gui.TogglePlayerWindow(player, GuiWindowType.Dice, null, OBJECT_INVALID, uiTarget);
                });
            
            builder.Create("random", "rand", "r")
                .Description("Roll a random number. Eg, /r 20")
                .Permissions(AuthorizationLevel.All)
                .Validate((user, args) =>
                {
                    // Missing range argument?
                    if (args.Length <= 0)
                    {
                        return "Please specify the maximum range for the random number. Valid range: 2-" + MAX_RANGE;
                    }

                    // Can't parse the amount?
                    if (!int.TryParse(args[0], out var value))
                    {
                        return "Please specify a value between 2 and " + MAX_RANGE + ".";
                    }

                    // Amount is outside of our allowed range?
                    if (value < 2 || value > MAX_RANGE)
                    {
                        return "Please specify a value between 2 and " + MAX_RANGE + ".";
                    }

                    return string.Empty;
                })
                .Action((user, target, location, args) =>
                {
                    var range = int.TryParse(args[0], out var value) ? value : 2;
                    var roll = Service.Random.Next(range);
                    AssignCommand(user, () => SpeakString($"d{range}: {roll}"));
                });

            return builder.Build();
        }
    }
}
