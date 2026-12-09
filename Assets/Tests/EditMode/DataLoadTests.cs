using System.Linq;
using NUnit.Framework;
using Polka.Model;

namespace Polka.Tests
{
    public class DataLoadTests
    {
        [Test]
        public void AllDataFilesLoadAndValidate()
        {
            var db = TestData.LoadFresh();
            Assert.AreEqual(8, db.Shift.Clients.Count, "8 клиентов в смене");
            Assert.AreEqual(29, db.Rules.Count, "29 пунктов регламента (разделы 0–6; 6.3 убран)");
            Assert.AreEqual(11, db.Mistakes.Count, "11 кодов ошибок");
            Assert.That(db.Items.Count, Is.GreaterThanOrEqualTo(14));
        }

        [Test]
        public void AtLeastSixtyPercentClientsAreHonest()
        {
            var clients = TestData.Db.Shift.Clients;
            Assert.That(clients.Count(c => c.Honest) / (float)clients.Count, Is.GreaterThanOrEqualTo(0.6f));
        }

        [Test]
        public void RatingHistoryStartsAt46()
        {
            var h = TestData.Db.Shift.RatingHistory;
            Assert.AreEqual(20, h.Count);
            Assert.AreEqual(4.6, h.Average(), 1e-6);
        }

        [Test]
        public void SwapPhoneHasWeightAndSerialMismatch()
        {
            var phone = TestData.Db.Item("I09");
            Assert.IsTrue(phone.WeightMismatch);
            Assert.AreEqual(0.32f, phone.WeightDeviation, 0.01f);
            Assert.IsTrue(phone.SerialMismatch);
            Assert.AreEqual(-14990, TestData.Db.Mistake(MistakeCodes.SwapAccepted).MoneyFor(phone.Price));
        }

        [Test]
        public void PatienceByPhaseAndType()
        {
            var s = TestData.Db.Shift;
            Assert.AreEqual(120f, s.PatienceAt(TimeUtil.Parse("10:00"), ClientType.Normal));
            Assert.AreEqual(90f, s.PatienceAt(TimeUtil.Parse("13:10"), ClientType.Normal));
            Assert.AreEqual(45f, s.PatienceAt(TimeUtil.Parse("15:40"), ClientType.Hurried));
            Assert.AreEqual(60f, s.PatienceAt(TimeUtil.Parse("18:40"), ClientType.Normal));
        }
    }
}
