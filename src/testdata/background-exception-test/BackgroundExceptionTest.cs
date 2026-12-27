// Copyright (c) Charlie Poole, Rob Prouse and Contributors. MIT License - see LICENSE.txt

using System;
using System.Threading;
using NUnit.Framework;

namespace NUnit.TestData
{
    // The agent's config file keeps an exception on a thread started by a test
    // from ending the agent process. Without the file, no results are reported.
    [TestFixture]
    public class BackgroundExceptionTest
    {
        [Test, Order(1)]
        public void ThreadThrows()
        {
            var thread = new Thread(() => throw new InvalidOperationException("Thrown on a background thread"));
            thread.Start();
            thread.Join();
        }

        [Test, Order(2)]
        public void AgentIsStillRunning()
        {
            Assert.Pass();
        }
    }
}
