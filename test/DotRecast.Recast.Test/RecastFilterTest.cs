/*
Copyright (c) 2009-2010 Mikko Mononen memon@inside.org
recast4j Copyright (c) 2015-2026 Piotr Piastucki piotr@jtilia.org
DotRecast Copyright (c) 2023-2026 Choi Ikpil ikpil@naver.com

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

using DotRecast.Core;
using DotRecast.Core.Numerics;
using NUnit.Framework;

namespace DotRecast.Recast.Test;

public class RecastFilterTest
{
    private static int AddSpan(RcHeightfield heightfield, int smin, int smax, int area, int next = RcSpanStore.Nil)
    {
        int index = heightfield.SpanAllocator.Alloc();
        heightfield.SpanStore[index] = new RcSpan { smin = smin, smax = smax, area = area, next = next };
        return index;
    }

    private static RcSpan Above(RcHeightfield heightfield, int span)
    {
        return heightfield.SpanStore[heightfield.SpanStore[span].next];
    }

    [Test]
    public void TestFilterLowHangingWalkableObstacles()
    {
        RcContext context = new RcContext();
        const int walkableHeight = 5;
        RcHeightfield heightfield = new RcHeightfield(1, 1, RcVec3f.Zero, RcVec3f.One, 1, 1, 0);

        // A span with no span above it is unchanged.
        int span = AddSpan(heightfield, 0, 1, 1);
        heightfield.spans[0] = span;

        RcFilters.FilterLowHangingWalkableObstacles(context, walkableHeight, heightfield);

        Assert.That(heightfield.SpanStore[heightfield.spans[0]].area, Is.EqualTo(1));

        // A span above the walkable height is unchanged.
        int secondSpan = AddSpan(heightfield, 1 + walkableHeight, 2 + walkableHeight, RcRecast.RC_NULL_AREA);
        span = AddSpan(heightfield, 0, 1, 1, secondSpan);
        heightfield.spans[0] = span;

        RcFilters.FilterLowHangingWalkableObstacles(context, walkableHeight, heightfield);

        Assert.That(heightfield.SpanStore[heightfield.spans[0]].area, Is.EqualTo(1));
        Assert.That(Above(heightfield, heightfield.spans[0]).area, Is.EqualTo(RcRecast.RC_NULL_AREA));

        heightfield.SpanStore[secondSpan].smin += 10;
        heightfield.SpanStore[secondSpan].smax += 10;

        RcFilters.FilterLowHangingWalkableObstacles(context, walkableHeight, heightfield);

        Assert.That(heightfield.SpanStore[heightfield.spans[0]].area, Is.EqualTo(1));
        Assert.That(Above(heightfield, heightfield.spans[0]).area, Is.EqualTo(RcRecast.RC_NULL_AREA));

        // A low obstacle below the walkable height becomes walkable.
        secondSpan = AddSpan(heightfield, 1 + (walkableHeight - 1), 2 + (walkableHeight - 1), RcRecast.RC_NULL_AREA);
        span = AddSpan(heightfield, 0, 1, 1, secondSpan);
        heightfield.spans[0] = span;

        RcFilters.FilterLowHangingWalkableObstacles(context, walkableHeight, heightfield);

        Assert.That(heightfield.SpanStore[heightfield.spans[0]].area, Is.EqualTo(1));
        Assert.That(Above(heightfield, heightfield.spans[0]).area, Is.EqualTo(1));

        // An obstacle that overlaps the walkable-height distance is unchanged.
        secondSpan = AddSpan(heightfield, 2 + (walkableHeight - 1), 3 + (walkableHeight - 1), RcRecast.RC_NULL_AREA);
        span = AddSpan(heightfield, 0, 1, 1, secondSpan);
        heightfield.spans[0] = span;

        RcFilters.FilterLowHangingWalkableObstacles(context, walkableHeight, heightfield);

        Assert.That(heightfield.SpanStore[heightfield.spans[0]].area, Is.EqualTo(1));
        Assert.That(Above(heightfield, heightfield.spans[0]).area, Is.EqualTo(RcRecast.RC_NULL_AREA));
    }

    [Test]
    public void TestFilterLedgeSpans()
    {
        RcContext context = new RcContext();
        const int walkableClimb = 5;
        const int walkableHeight = 10;
        RcHeightfield heightfield = new RcHeightfield(
            10, 10, RcVec3f.Zero, new RcVec3f(10, 1, 10), 1, 1, 0);

        for (int x = 0; x < heightfield.width; ++x)
        {
            for (int z = 0; z < heightfield.height; ++z)
            {
                heightfield.spans[x + z * heightfield.width] = AddSpan(heightfield, 0, 1, 1);
            }
        }

        RcFilters.FilterLedgeSpans(context, walkableHeight, walkableClimb, heightfield);

        for (int x = 0; x < heightfield.width; ++x)
        {
            for (int z = 0; z < heightfield.height; ++z)
            {
                int spanIndex = heightfield.spans[x + z * heightfield.width];
                Assert.That(spanIndex, Is.Not.EqualTo(RcSpanStore.Nil));
                RcSpan span = heightfield.SpanStore[spanIndex];

                if (x == 0 || z == 0 || x == 9 || z == 9)
                {
                    Assert.That(span.area, Is.EqualTo(RcRecast.RC_NULL_AREA),
                        $"Edge span at ({x}, {z}) should be marked unwalkable");
                }
                else
                {
                    Assert.That(span.area, Is.EqualTo(1),
                        $"Interior span at ({x}, {z}) should remain walkable");
                }

                Assert.That(span.next, Is.EqualTo(RcSpanStore.Nil));
                Assert.That(span.smin, Is.Zero);
                Assert.That(span.smax, Is.EqualTo(1));
            }
        }
    }

    [Test]
    public void TestFilterWalkableLowHeightSpans()
    {
        RcContext context = new RcContext();
        const int walkableHeight = 5;
        RcHeightfield heightfield = new RcHeightfield(1, 1, RcVec3f.Zero, RcVec3f.One, 1, 1, 0);

        // A span with nothing above it is unchanged.
        int span = AddSpan(heightfield, 0, 1, 1);
        heightfield.spans[0] = span;

        RcFilters.FilterWalkableLowHeightSpans(context, walkableHeight, heightfield);

        Assert.That(heightfield.SpanStore[heightfield.spans[0]].area, Is.EqualTo(1));

        // A span with enough room above it is unchanged.
        int overheadSpan = AddSpan(heightfield, 10, 11, RcRecast.RC_NULL_AREA);
        span = AddSpan(heightfield, 0, 1, 1, overheadSpan);
        heightfield.spans[0] = span;

        RcFilters.FilterWalkableLowHeightSpans(context, walkableHeight, heightfield);

        Assert.That(heightfield.SpanStore[heightfield.spans[0]].area, Is.EqualTo(1));
        Assert.That(Above(heightfield, heightfield.spans[0]).area, Is.EqualTo(RcRecast.RC_NULL_AREA));

        // A span with a low-hanging obstacle becomes unwalkable.
        overheadSpan = AddSpan(heightfield, 3, 4, RcRecast.RC_NULL_AREA);
        span = AddSpan(heightfield, 0, 1, 1, overheadSpan);
        heightfield.spans[0] = span;

        RcFilters.FilterWalkableLowHeightSpans(context, walkableHeight, heightfield);

        Assert.That(heightfield.SpanStore[heightfield.spans[0]].area, Is.EqualTo(RcRecast.RC_NULL_AREA));
        Assert.That(Above(heightfield, heightfield.spans[0]).area, Is.EqualTo(RcRecast.RC_NULL_AREA));
    }
}
