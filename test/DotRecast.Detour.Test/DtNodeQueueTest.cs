using System.Collections.Generic;
using DotRecast.Core;
using DotRecast.Core.Collections.Extensions;
using NUnit.Framework;

namespace DotRecast.Detour.Test;

public class DtNodeQueueTest
{
    private static List<DtNode> ShuffledNodes(int count)
    {
        var nodes = new List<DtNode>();
        for (int i = 0; i < count; ++i)
        {
            var node = new DtNode(i);
            node.total = i;
            nodes.Add(node);
        }

        nodes.Shuffle();
        return nodes;
    }

    [Test]
    public void TestPushAndPop()
    {
        var queue = new DtNodeQueue();

        // check count
        Assert.That(queue.Count(), Is.EqualTo(0));
        
        // null push
        queue.Push(null);
        Assert.That(queue.Count(), Is.EqualTo(0));

        // test push
        const int count = 1000;
        var expectedNodes = ShuffledNodes(count);
        foreach (var node in expectedNodes)
        {
            queue.Push(node);
        }

        Assert.That(queue.Count(), Is.EqualTo(count));

        // test pop
        expectedNodes.Sort(DtNode.ComparisonNodeTotal);
        foreach (var node in expectedNodes)
        {
            Assert.That(queue.Peek(), Is.SameAs(node));
            Assert.That(queue.Pop(), Is.SameAs(node));
        }

        Assert.That(queue.Count(), Is.EqualTo(0));
    }

    [Test]
    public void TestClear()
    {
        var queue = new DtNodeQueue();

        const int count = 555;
        var expectedNodes = ShuffledNodes(count);
        foreach (var node in expectedNodes)
        {
            queue.Push(node);
        }

        Assert.That(queue.Count(), Is.EqualTo(count));

        queue.Clear();
        Assert.That(queue.Count(), Is.EqualTo(0));
        Assert.That(queue.IsEmpty(), Is.True);
    }
    
    [Test]
    public void TestModify()
    {
        var queue = new DtNodeQueue();

        const int count = 5000;
        var expectedNodes = ShuffledNodes(count);
        
        foreach (var node in expectedNodes)
        {
            queue.Push(node);
        }

        // check modify
        queue.Modify(null);

        // change total and modify immediately, one node at a time.
        // a heap can only be rebalanced incrementally - mutating a key requires
        // an immediate Modify() before any other key changes, which is exactly
        // how DtNavMeshQuery uses the open list.
        var r = new RcRand();
        foreach (var node in expectedNodes)
        {
            node.total = r.NextInt32() % (count / 50); // duplication for test
            queue.Modify(node);
        }
        
        // check
        expectedNodes.Sort(DtNode.ComparisonNodeTotal);
        foreach (var node in expectedNodes)
        {
            Assert.That(queue.Pop(), Is.SameAs(node));
        }
    } 

    // The order must be exactly that of a full sort: the pop order decides which
    // of several equally cheap paths a search returns.
    [Test]
    public void TestInterleavedOperationsMatchSort()
    {
        var r = new RcRand(1);
        var queue = new DtNodeQueue();
        var expected = new List<DtNode>();
        var idle = ShuffledNodes(2000);

        for (int step = 0; step < 20000; ++step)
        {
            int action = r.NextInt32() % 8;
            if (action < 4 && idle.Count > 0)
            {
                var node = idle[^1];
                idle.RemoveAt(idle.Count - 1);
                node.total = r.NextInt32() % 50; // many ties
                queue.Push(node);
                expected.Add(node);
            }
            else if (action < 6 && expected.Count > 0)
            {
                var node = expected[r.NextInt32() % expected.Count];
                node.total = r.NextInt32() % 50; // up as well as down
                queue.Modify(node);
            }
            else if (expected.Count > 0)
            {
                expected.Sort(DtNode.ComparisonNodeTotal);
                Assert.That(queue.Pop(), Is.SameAs(expected[0]));
                idle.Add(expected[0]); // reused, as the node pool does
                expected.RemoveAt(0);
            }

            Assert.That(queue.Count(), Is.EqualTo(expected.Count));
        }
    }

    [Test]
    public void TestReuseAfterClear()
    {
        var queue = new DtNodeQueue();
        var nodes = ShuffledNodes(100);
        foreach (var node in nodes)
            queue.Push(node);

        queue.Clear();

        // Modify on a node that is no longer queued pushes it.
        nodes.Sort(DtNode.ComparisonNodeTotal);
        queue.Modify(nodes[7]);
        queue.Push(nodes[3]);

        Assert.That(queue.Count(), Is.EqualTo(2));
        Assert.That(queue.Pop(), Is.SameAs(nodes[3]));
        Assert.That(queue.Pop(), Is.SameAs(nodes[7]));
        Assert.Throws<System.InvalidOperationException>(() => queue.Pop());
    }
}
