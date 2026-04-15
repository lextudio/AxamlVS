using System;
using AvaloniaVS.Services;
using Xunit;

namespace AvaloniaVS.Shared.Tests
{
    public class LanguageServerManagerTests
    {
        [Fact]
        public void SetConnected_RaisesEvents_And_TogglesState()
        {
            bool connectedRaised = false;
            bool disconnectedRaised = false;

            EventHandler onConnected = (s, e) => connectedRaised = true;
            EventHandler onDisconnected = (s, e) => disconnectedRaised = true;

            LanguageServerManager.Connected += onConnected;
            LanguageServerManager.Disconnected += onDisconnected;

            try
            {
                LanguageServerManager.SetConnected(true);
                Assert.True(LanguageServerManager.IsConnected);
                Assert.True(connectedRaised);

                LanguageServerManager.SetConnected(false);
                Assert.False(LanguageServerManager.IsConnected);
                Assert.True(disconnectedRaised);
            }
            finally
            {
                LanguageServerManager.Connected -= onConnected;
                LanguageServerManager.Disconnected -= onDisconnected;
            }
        }
    }
}
