using System.Linq;
using Bastion.Engine;
using Xunit;
using static Bastion.Engine.Tests.RunsHelpers;

namespace Bastion.Engine.Tests
{
    /// <summary>
    /// 0.14.23, Producto's two more of 29/11: no recruiting in a run (cuadro 224), and a way proposed by each player at once
    /// (the report's nota 4), the first the other accepts going.
    /// </summary>
    public class TwoWaysTests
    {
        private static readonly int[] Here = { 0, 1 };

        [Fact(DisplayName = "0.14.23 › no recruiting in a run: soldiers come from the stops")]
        public void NoRecruitingInARun()
        {
            var c = Solo();
            var before = c.Soldiers.Count;
            Refused(RunTexts.NoRecruiting, c, new RecruitCommand());
            Refused(RunTexts.NoRecruiting, c, new RecruitCommand { Squad = true });
            Assert.Equal(before, c.Soldiers.Count);
        }

        private static (CampaignState C, string A, string B) TwoChoices(int seed = 1)
        {
            var c = Two(seed);
            Start(c);
            var choices = RunMap.Choices(c.Run!);
            Assert.True(choices.Count >= 2);
            return (c, choices[0].Id, choices[1].Id);
        }

        [Fact(DisplayName = "0.14.23 › each player a way at once; the first the other accepts goes, the other with it")]
        public void EachPlayerAWay()
        {
            var (c, a, b) = TwoChoices();
            Ok(c, new ChooseNodeCommand { Node = a }, 0, Here);
            Ok(c, new ChooseNodeCommand { Node = b }, 1, Here);
            Assert.Equal(new[] { (0, a), (1, b) }, Runs.WayProposals(c).Select((p) => (p.By, ((ChooseNodeAction)p.Action).Node)));
            // One each: not a second of one's own (the other's way would be a yes: TheOthersWayWithBothOpen).
            var third = RunMap.Choices(c.Run!).Select((x) => x.Id).FirstOrDefault((id) => id != a && id != b) ?? a;
            Refused(RunTexts.Pending, c, new ChooseNodeCommand { Node = third }, 0, Here);
            // The first player takes the other's way.
            var r = Ok(c, new VoteCommand { Accept = true }, 0, Here);
            Assert.True(r.Launch);
            Assert.Equal(b, c.Run!.At);
            Assert.Null(c.Proposal);
            Assert.Null(c.SecondProposal);
        }

        [Fact(DisplayName = "0.14.23 › a way said no to or withdrawn goes alone; the other's stays")]
        public void ANoOrAWithdrawalGoesAlone()
        {
            var (c, a, b) = TwoChoices();
            Ok(c, new ChooseNodeCommand { Node = a }, 0, Here);
            Ok(c, new ChooseNodeCommand { Node = b }, 1, Here);
            // The second player says no to the first's: theirs stays, first.
            Ok(c, new VoteCommand { Accept = false }, 1, Here);
            Assert.Equal((1, b), (c.Proposal!.By, ((ChooseNodeAction)c.Proposal.Action).Node));
            Assert.Null(c.SecondProposal);
            // Again; then the second withdraws theirs.
            Ok(c, new ChooseNodeCommand { Node = a }, 0, Here);
            Assert.Equal(0, c.SecondProposal!.By);
            Ok(c, new WithdrawCommand(), 1, Here);
            Assert.Equal((0, a), (c.Proposal!.By, ((ChooseNodeAction)c.Proposal.Action).Node));
            Assert.Null(c.SecondProposal);
            Assert.NotEqual(a, c.Run!.At);
        }

        [Fact(DisplayName = "0.14.23 › the same way as the other's is a yes to it")]
        public void TheSameWayIsAYes()
        {
            var (c, a, _) = TwoChoices();
            Ok(c, new ChooseNodeCommand { Node = a }, 0, Here);
            var r = Ok(c, new ChooseNodeCommand { Node = a }, 1, Here);
            Assert.True(r.Launch);
            Assert.Equal(a, c.Run!.At);
            Assert.Null(c.Proposal);
            Assert.Null(c.SecondProposal);
        }

        [Theory(DisplayName = "0.14.24 › with both ways open, the other's way proposed is a yes to it, first or second")]
        [InlineData(1)]
        [InlineData(0)]
        public void TheOthersWayWithBothOpen(int slot)
        {
            // Pruebas' pass of the 0.14.23: Ana, with her own way open, proposed Pepe's and was told «Ya hay una propuesta pendiente.».
            var (c, a, b) = TwoChoices();
            Ok(c, new ChooseNodeCommand { Node = a }, 0, Here);
            Ok(c, new ChooseNodeCommand { Node = b }, 1, Here);
            var theirs = slot == 1 ? a : b;
            var r = Ok(c, new ChooseNodeCommand { Node = theirs }, slot, Here);
            Assert.True(r.Launch);
            Assert.Equal(theirs, c.Run!.At);
            Assert.Null(c.Proposal);
            Assert.Null(c.SecondProposal);
        }
    }
}
