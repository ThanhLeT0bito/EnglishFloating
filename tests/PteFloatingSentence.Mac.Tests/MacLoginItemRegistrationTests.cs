using PteFloatingSentence.Mac.Infrastructure;

namespace PteFloatingSentence.Mac.Tests;

[TestClass]
public sealed class MacLoginItemRegistrationTests
{
    [TestMethod]
    public void SetEnabled_ReconcilesAndSkipsAlreadyEnabledRegistration()
    {
        var access = new LoginAccess();
        var registration = new MacLoginItemRegistration(access);
        registration.SetEnabled(true);
        registration.SetEnabled(true);
        Assert.IsTrue(registration.IsEnabled());
        Assert.AreEqual(1, access.RegisterCalls);
        registration.SetEnabled(false);
        Assert.IsFalse(registration.IsEnabled());
    }

    [TestMethod]
    public void RequiresApproval_IsNotReportedAsEnabledAndCanBeRemoved()
    {
        var access = new LoginAccess { Status = MacLoginItemStatus.RequiresApproval };
        var registration = new MacLoginItemRegistration(access);
        Assert.IsFalse(registration.IsEnabled());
        var error = Assert.ThrowsException<InvalidOperationException>(() => registration.SetEnabled(true));
        StringAssert.Contains(error.Message, "System Settings");
        registration.SetEnabled(false);
        Assert.AreEqual(MacLoginItemStatus.NotRegistered, access.Status);
    }

    private sealed class LoginAccess : IMacLoginItemAccess
    {
        public MacLoginItemStatus Status { get; set; }
        public int RegisterCalls { get; private set; }
        public MacLoginItemStatus GetStatus() => Status;
        public void Register() { RegisterCalls++; Status = MacLoginItemStatus.Enabled; }
        public void Unregister() => Status = MacLoginItemStatus.NotRegistered;
    }
}
