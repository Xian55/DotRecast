/*
Copyright (c) 2009-2010 Mikko Mononen memon@inside.org
recast4j copyright (c) 2015-2019 Piotr Piastucki piotr@jtilia.org
DotRecast Copyright (c) 2023-2024 Choi Ikpil ikpil@naver.com

This software is provided 'as-is', without any express or implied
warranty.  In no event will the authors be held liable for any damages
arising from the use of this software.
Permission is granted to anyone to use this software for any purpose,
including commercial applications, and to alter it and redistribute it
freely, subject to the following restrictions:
1. The origin of this software must not be misrepresented; you must not
 claim that you wrote the original software. If you use this software
 in a product, an acknowledgment in the product documentation would be
 appreciated but is not required.
2. Altered source versions must be plainly marked as such, and must not be
 misrepresented as being the original software.
3. This notice may not be removed or altered from any source distribution.
*/

using System;
using System.Runtime.CompilerServices;

namespace DotRecast.Detour
{
    /// The open list of the A* searches: a binary min-heap ordered by
    /// #DtNode.ComparisonNodeTotal.
    ///
    /// Every node carries its own slot (#DtNode.heapIndex), so #Modify finds it
    /// without a scan and all operations are O(log n). The order is total -
    /// ties on the cost are broken by the node index, which is unique within a
    /// pool - so nodes come out in exactly the order a full sort would give.
    ///
    /// A node may be in at most one queue, once.
    public class DtNodeQueue
    {
        private const int InitialCapacity = 256;

        /// The key is copied next to the reference so that sifting compares
        /// within the array instead of following a pointer per comparison. It
        /// also keeps the heap consistent when a caller lowers #DtNode.total
        /// before calling #Modify, which is what every search does.
        private struct Entry
        {
            public float total;
            public int ptr;
            public DtNode node;
        }

        private Entry[] m_heap = new Entry[InitialCapacity];
        private int m_size;

        public int Count()
        {
            return m_size;
        }

        public void Clear()
        {
            Array.Clear(m_heap, 0, m_size);
            m_size = 0;
        }

        public DtNode Peek()
        {
            if (m_size == 0)
                ThrowEmpty();

            return m_heap[0].node;
        }

        public DtNode Pop()
        {
            if (m_size == 0)
                ThrowEmpty();

            Entry[] heap = m_heap;
            DtNode result = heap[0].node;

            int last = --m_size;
            Entry moved = heap[last];
            heap[last] = default;
            if (last > 0)
                SiftDown(heap, 0, last, moved);

            return result;
        }

        public void Push(DtNode node)
        {
            if (null == node)
                return;

            if (Contains(node))
            {
                Modify(node);
                return;
            }

            if (m_size == m_heap.Length)
                Grow();

            SiftUp(m_heap, m_size++, NewEntry(node));
        }

        /// Restores the order after #DtNode.total changed, in either direction.
        /// A node that is not queued is pushed.
        public void Modify(DtNode node)
        {
            if (null == node)
                return;

            if (!Contains(node))
            {
                Push(node);
                return;
            }

            Entry[] heap = m_heap;
            Entry entry = NewEntry(node);
            int index = node.heapIndex;
            if (index > 0 && Less(entry, heap[(index - 1) >> 1]))
                SiftUp(heap, index, entry);
            else
                SiftDown(heap, index, m_size, entry);
        }

        public bool IsEmpty()
        {
            return 0 == m_size;
        }

        /// The slot is only a hint: it goes stale when the node is popped or the
        /// queue is cleared, so it counts only if the slot still holds the node.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private bool Contains(DtNode node)
        {
            int index = node.heapIndex;
            return (uint)index < (uint)m_size && ReferenceEquals(m_heap[index].node, node);
        }

        private static Entry NewEntry(DtNode node)
        {
            Entry entry;
            entry.total = node.total;
            entry.ptr = node.ptr;
            entry.node = node;
            return entry;
        }

        /// Same order as #DtNode.ComparisonNodeTotal, including for NaN.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool Less(in Entry a, in Entry b)
        {
            if (a.total < b.total)
                return true;

            if (a.total > b.total)
                return false;

            int compare = a.total.CompareTo(b.total);
            return compare != 0 ? compare < 0 : a.ptr < b.ptr;
        }

        private static void SiftUp(Entry[] heap, int index, in Entry entry)
        {
            while (index > 0)
            {
                int parent = (index - 1) >> 1;
                if (!Less(entry, heap[parent]))
                    break;

                heap[index] = heap[parent];
                heap[index].node.heapIndex = index;
                index = parent;
            }

            heap[index] = entry;
            entry.node.heapIndex = index;
        }

        private static void SiftDown(Entry[] heap, int index, int size, in Entry entry)
        {
            while (true)
            {
                int child = (index << 1) + 1;
                if (child >= size)
                    break;

                if (child + 1 < size && Less(heap[child + 1], heap[child]))
                    child++;

                if (!Less(heap[child], entry))
                    break;

                heap[index] = heap[child];
                heap[index].node.heapIndex = index;
                index = child;
            }

            heap[index] = entry;
            entry.node.heapIndex = index;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void Grow()
        {
            Array.Resize(ref m_heap, m_heap.Length * 2);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ThrowEmpty()
        {
            throw new InvalidOperationException("The node queue is empty.");
        }
    }
}
