namespace MathNote.Domain;

public enum LineRelationKind
{
    Parallel,
    Perpendicular
}

/// <summary>
/// Creates geometry in the persisted document without UI or WPF dependencies.
/// All entry points validate their inputs and preserve stable point references.
/// </summary>
public sealed class GeometryConstructionService
{
    public const string DefaultColor = "#374151";
    public const string DefaultLineColor = "#374151";
    public const string DefaultShapeColor = "#C26D3A";
    public const string DefaultShapeFillColor = "#F1D8CA";
    public const string FreePointColor = "#2563EB";
    public const string ConstrainedPointColor = "#60A5FA";
    public const string DependentPointColor = "#52525B";

    public static string DefaultPointColor(GeometryPointKind kind) => kind switch
    {
        GeometryPointKind.Free => FreePointColor,
        GeometryPointKind.PointOnLine or GeometryPointKind.PointOnCircle => ConstrainedPointColor,
        _ => DependentPointColor
    };

    public static string DefaultFigureColor(GeometryKind kind) => kind switch
    {
        GeometryKind.Polygon or GeometryKind.Triangle or GeometryKind.Circle or
            GeometryKind.Semicircle or GeometryKind.CircularArc or GeometryKind.CircularSector or
            GeometryKind.Ellipse or GeometryKind.Hyperbola or GeometryKind.Parabola or GeometryKind.Conic =>
            DefaultShapeColor,
        _ => DefaultLineColor
    };

    public static string DefaultFigureFillColor(GeometryKind kind) =>
        kind is GeometryKind.Polygon or GeometryKind.Triangle or GeometryKind.CircularSector
            ? DefaultShapeFillColor
            : DefaultFigureColor(kind);

    private readonly NoteDocument _document;

    public GeometryConstructionService(NoteDocument document) =>
        _document = document ?? throw new ArgumentNullException(nameof(document));

    public GeometryPoint AddFreePoint(double x, double y, string? label = null)
    {
        EnsureFinite(x, nameof(x));
        EnsureFinite(y, nameof(y));
        var point = new GeometryPoint
        {
            Label = string.IsNullOrWhiteSpace(label) ? GeometryEngine.NextLabel(_document) : label.Trim(),
            X = x,
            Y = y,
            Color = FreePointColor
        };
        EnsureUniqueLabel(point.Label);
        _document.Points.Add(point);
        return point;
    }

    public GeometryItem AddFigure(GeometryKind kind, IEnumerable<Guid> pointIds,
        string? name = null)
    {
        var ids = pointIds?.ToList() ?? throw new ArgumentNullException(nameof(pointIds));
        int minimum = kind switch
        {
            GeometryKind.Polygon or GeometryKind.Triangle or GeometryKind.Ellipse or
                GeometryKind.CircularArc or GeometryKind.CircularSector or GeometryKind.Angle => 3,
            GeometryKind.Segment or GeometryKind.Line or GeometryKind.Ray or GeometryKind.Vector or
                GeometryKind.Polyline or GeometryKind.Circle or GeometryKind.Semicircle => 2,
            _ => 0
        };
        if (ids.Count < minimum)
            throw new InvalidDataException($"{kind} needs at least {minimum} point(s).");
        EnsurePointsExist(ids);
        if (kind is GeometryKind.Polygon or GeometryKind.Triangle && ids.Distinct().Count() != ids.Count)
            throw new InvalidDataException("A polygon needs distinct vertices.");

        var item = new GeometryItem
        {
            Kind = kind,
            PointIds = ids,
            Name = string.IsNullOrWhiteSpace(name) ? NextObjectName(kind) : name.Trim(),
            Color = DefaultFigureColor(kind),
            FillColor = DefaultFigureFillColor(kind)
        };
        EnsureUniqueObjectName(item.Name);
        _document.Geometry.Add(item);
        return item;
    }

    public GeometryItem AddPolygon(IEnumerable<Guid> pointIds, string? name = null) =>
        AddClosedPolygon(GeometryKind.Polygon, pointIds, name);

    public GeometryItem AddTriangle(IEnumerable<Guid> pointIds, string? name = null) =>
        AddClosedPolygon(GeometryKind.Triangle, pointIds, name);

    private GeometryItem AddClosedPolygon(GeometryKind kind, IEnumerable<Guid> pointIds, string? name)
    {
        var ids = pointIds?.ToList() ?? throw new ArgumentNullException(nameof(pointIds));
        if (kind == GeometryKind.Triangle && ids.Count != 3)
            throw new InvalidDataException("A triangle needs exactly three vertices.");
        var polygon = AddFigure(kind, ids, name);
        polygon.PolygonEdgesInitialized = true;

        // Polygon sides are first-class objects, like GeoGebra's a, b, c sides.
        // That lets users select, style, measure and construct a midpoint from an edge
        // without the filled polygon swallowing the hit-test.
        for (int index = 0; index < ids.Count; index++)
        {
            Guid first = ids[index], second = ids[(index + 1) % ids.Count];
            var edge = AddFigure(GeometryKind.Segment, [first, second]);
            edge.OwnerId = polygon.Id;
            edge.Color = polygon.Color;
            edge.FillColor = polygon.Color;
        }
        return polygon;
    }

    /// <summary>
    /// Backfills first-class sides for notebooks created before polygon edges were
    /// persisted as selectable segment objects. Returns the number of sides added.
    /// </summary>
    public int EnsurePolygonEdges()
    {
        int changed = 0;
        foreach (var polygon in _document.Geometry
                     .Where(item => item.Kind is GeometryKind.Polygon or GeometryKind.Triangle)
                     .ToList())
        {
            var ids = polygon.PointIds;
            if (ids.Count < 3) continue;
            if (polygon.PolygonEdgesInitialized) continue;
            for (int index = 0; index < ids.Count; index++)
            {
                Guid first = ids[index], second = ids[(index + 1) % ids.Count];
                var edge = _document.Geometry.LastOrDefault(item =>
                    (item.OwnerId is null || item.OwnerId == polygon.Id) &&
                    item.Kind == GeometryKind.Segment && item.PointIds.Count == 2 &&
                    ((item.PointIds[0] == first && item.PointIds[1] == second) ||
                     (item.PointIds[0] == second && item.PointIds[1] == first)));
                if (edge is null)
                {
                    edge = AddFigure(GeometryKind.Segment, [first, second]);
                    edge.Color = polygon.Color;
                    edge.FillColor = polygon.Color;
                }
                edge.OwnerId = polygon.Id;
                changed++;
            }
            polygon.PolygonEdgesInitialized = true;
            changed++;
        }
        return changed;
    }

    public IReadOnlySet<Guid> ExpandOwnedFigureIds(IEnumerable<Guid> itemIds)
    {
        var result = itemIds.ToHashSet();
        bool expanded;
        do
        {
            expanded = false;
            foreach (var child in _document.Geometry.Where(item =>
                         item.OwnerId is Guid ownerId && result.Contains(ownerId)))
                expanded |= result.Add(child.Id);
        } while (expanded);
        return result;
    }

    public int DeleteFigures(IEnumerable<Guid> itemIds)
    {
        var ids = ExpandOwnedFigureIds(itemIds);
        var removed = _document.Geometry.Where(item => ids.Contains(item.Id)).ToList();
        if (removed.Count == 0) return 0;
        return _document.Geometry.RemoveAll(item => ids.Contains(item.Id) ||
            (item.Kind == GeometryKind.Measurement && removed.Any(source =>
                source.Kind != GeometryKind.Measurement && item.PointIds.SequenceEqual(source.PointIds))));
    }

    public GeometryPoint AddMidpoint(Guid first, Guid second)
    {
        if (first == second) throw new InvalidDataException("A midpoint needs two distinct points.");
        EnsurePointsExist([first, second]);
        var existing = _document.Points.FirstOrDefault(point =>
            point.Kind == GeometryPointKind.Midpoint && point.Parents.Count == 2 &&
            ((point.Parents[0] == first && point.Parents[1] == second) ||
             (point.Parents[0] == second && point.Parents[1] == first)));
        if (existing is not null) return existing;

        var point = new GeometryPoint
        {
            Label = GeometryEngine.NextLabel(_document),
            Kind = GeometryPointKind.Midpoint,
            Parents = [first, second],
            Color = DependentPointColor
        };
        _document.Points.Add(point);
        SetResolvedPosition(point);
        return point;
    }

    /// <summary>Creates both visible contact points and their tangent lines from an external point.</summary>
    public IReadOnlyList<(GeometryPoint Contact, GeometryItem Line)> AddExternalTangents(
        Guid sourceId, Guid centerId, Guid radiusId)
    {
        EnsurePointsExist([sourceId, centerId, radiusId]);
        var source = GeometryEngine.Resolve(_document, sourceId);
        var center = GeometryEngine.Resolve(_document, centerId);
        var radius = GeometryEngine.Resolve(_document, radiusId);
        double distanceSquared = SquaredDistance(source, center);
        double radiusSquared = SquaredDistance(radius, center);
        if (radiusSquared < 0.000001 || distanceSquared <= radiusSquared + 0.000001)
            throw new InvalidDataException("Two tangent lines need a non-degenerate circle and an external point.");

        var added = new List<(GeometryPoint Contact, GeometryItem Line)>();
        var addedPoints = new List<GeometryPoint>();
        var addedLines = new List<GeometryItem>();
        try
        {
            for (int branch = 0; branch < 2; branch++)
            {
                var contact = new GeometryPoint
                {
                    Label = GeometryEngine.NextLabel(_document),
                    Kind = GeometryPointKind.TangentPoint,
                    Parents = [sourceId, centerId, radiusId], Parameter1 = branch,
                    IsVisible = true, ShowLabel = true,
                    Color = DependentPointColor
                };
                _document.Points.Add(contact);
                addedPoints.Add(contact);
                SetResolvedPosition(contact);
                GeometryItem line = AddFigure(GeometryKind.Line, [sourceId, contact.Id]);
                addedLines.Add(line);
                added.Add((contact, line));
            }
            return added;
        }
        catch
        {
            foreach (var line in addedLines) _document.Geometry.Remove(line);
            foreach (var contact in addedPoints) _document.Points.Remove(contact);
            throw;
        }
    }

    public GeometryPoint AddCentroid(IEnumerable<Guid> vertices)
    {
        var ids = vertices?.ToList() ?? throw new ArgumentNullException(nameof(vertices));
        if (ids.Count < 3 || ids.Distinct().Count() != ids.Count)
            throw new InvalidDataException("A centroid needs at least three distinct vertices.");
        EnsurePointsExist(ids);
        var set = ids.ToHashSet();
        var existing = _document.Points.FirstOrDefault(point =>
            point.Kind == GeometryPointKind.Centroid && point.Parents.Count == ids.Count &&
            point.Parents.All(set.Contains));
        if (existing is not null) return existing;

        var point = new GeometryPoint
        {
            Label = GeometryEngine.NextLabel(_document),
            Kind = GeometryPointKind.Centroid,
            Parents = ids,
            Color = DependentPointColor
        };
        _document.Points.Add(point);
        SetResolvedPosition(point);
        return point;
    }

    public (GeometryPoint Helper, GeometryItem Line) AddRelatedLine(
        LineRelationKind relation, Guid through, Guid basisFirst, Guid basisSecond)
    {
        if (basisFirst == basisSecond)
            throw new InvalidDataException("The reference line needs two distinct points.");
        EnsurePointsExist([through, basisFirst, basisSecond]);
        var first = GeometryEngine.Resolve(_document, basisFirst);
        var second = GeometryEngine.Resolve(_document, basisSecond);
        if (SquaredDistance(first, second) < 0.000001)
            throw new InvalidDataException("The reference line needs two distinct positions.");

        var helper = new GeometryPoint
        {
            Label = GeometryEngine.NextLabel(_document),
            Kind = relation == LineRelationKind.Parallel
                ? GeometryPointKind.ParallelHelper
                : GeometryPointKind.PerpendicularHelper,
            Parents = [through, basisFirst, basisSecond],
            Color = DependentPointColor,
            ShowLabel = false,
            IsVisible = false
        };
        _document.Points.Add(helper);
        try
        {
            SetResolvedPosition(helper);
            var line = AddFigure(GeometryKind.Line, [through, helper.Id]);
            return (helper, line);
        }
        catch
        {
            _document.Points.Remove(helper);
            throw;
        }
    }

    public (GeometryPoint Center, GeometryItem Circle) AddCircleThroughThreePoints(
        Guid first, Guid second, Guid third)
    {
        var ids = new[] { first, second, third };
        if (ids.Distinct().Count() != 3)
            throw new InvalidDataException("A circle needs three distinct points.");
        EnsurePointsExist(ids);
        var center = new GeometryPoint
        {
            Label = GeometryEngine.NextLabel(_document),
            Kind = GeometryPointKind.Circumcenter,
            Parents = ids.ToList(),
            Color = DependentPointColor,
            IsVisible = false,
            ShowLabel = false
        };
        _document.Points.Add(center);
        try
        {
            SetResolvedPosition(center);
            var circle = AddFigure(GeometryKind.Circle, [center.Id, first, second, third]);
            return (center, circle);
        }
        catch
        {
            _document.Points.Remove(center);
            throw;
        }
    }

    public (GeometryPoint RadiusPoint, GeometryItem Circle) AddCompassCircle(
        Guid center, Guid radiusFirst, Guid radiusSecond)
    {
        EnsurePointsExist([center, radiusFirst, radiusSecond]);
        var first = GeometryEngine.Resolve(_document, radiusFirst);
        var second = GeometryEngine.Resolve(_document, radiusSecond);
        if (SquaredDistance(first, second) < 0.000001)
            throw new InvalidDataException("A compass radius needs two distinct points.");

        var radiusPoint = new GeometryPoint
        {
            Label = GeometryEngine.NextLabel(_document),
            Kind = GeometryPointKind.CopyDistance,
            Parents = [center, radiusFirst, radiusSecond],
            Color = DependentPointColor,
            IsVisible = false,
            ShowLabel = false
        };
        _document.Points.Add(radiusPoint);
        try
        {
            SetResolvedPosition(radiusPoint);
            return (radiusPoint, AddFigure(GeometryKind.Circle, [center, radiusPoint.Id]));
        }
        catch
        {
            _document.Points.Remove(radiusPoint);
            throw;
        }
    }

    public GeometryPoint AddReflectionInLine(Guid source, Guid lineFirst, Guid lineSecond)
    {
        if (lineFirst == lineSecond)
            throw new InvalidDataException("A mirror line needs two distinct points.");
        return AddDependentTransform(GeometryPointKind.ReflectInLine,
            [source, lineFirst, lineSecond]);
    }

    public GeometryPoint AddReflectionInPoint(Guid source, Guid center) =>
        AddDependentTransform(GeometryPointKind.ReflectInPoint, [source, center]);

    public GeometryPoint AddTranslation(Guid source, Guid vectorStart, Guid vectorEnd)
    {
        if (vectorStart == vectorEnd)
            throw new InvalidDataException("A translation vector needs two distinct points.");
        return AddDependentTransform(GeometryPointKind.TranslateByVector,
            [source, vectorStart, vectorEnd]);
    }

    public GeometryPoint AddRotation(Guid source, Guid center, double angleRadians)
    {
        EnsureFinite(angleRadians, nameof(angleRadians));
        return AddDependentTransform(GeometryPointKind.RotateAroundPoint,
            [source, center], angleRadians);
    }

    public GeometryPoint AddDilation(Guid source, Guid center, double factor)
    {
        EnsureFinite(factor, nameof(factor));
        return AddDependentTransform(GeometryPointKind.DilateFromPoint,
            [source, center], factor);
    }

    public GeometryPoint AddInversion(Guid source, Guid center, Guid radiusPoint) =>
        AddDependentTransform(GeometryPointKind.InvertInCircle,
            [source, center, radiusPoint]);

    private GeometryPoint AddDependentTransform(GeometryPointKind kind,
        IReadOnlyList<Guid> parents, double parameter = 0)
    {
        EnsurePointsExist(parents);
        var source = _document.Points.First(point => point.Id == parents[0]);
        var transformed = new GeometryPoint
        {
            Label = GeometryEngine.NextLabel(_document),
            Kind = kind,
            Parents = parents.ToList(),
            Parameter1 = parameter,
            Color = DependentPointColor,
            Opacity = source.Opacity,
            Size = source.Size,
            ShowLabel = source.IsVisible && source.ShowLabel,
            IsVisible = source.IsVisible
        };
        _document.Points.Add(transformed);
        try
        {
            SetResolvedPosition(transformed);
            return transformed;
        }
        catch
        {
            _document.Points.Remove(transformed);
            throw;
        }
    }

    public GeometryPoint DuplicatePoint(Guid pointId, double offsetX = 20, double offsetY = 20)
    {
        var source = _document.Points.FirstOrDefault(point => point.Id == pointId) ??
            throw new InvalidDataException($"Unknown geometry point '{pointId}'.");
        var position = GeometryEngine.Resolve(_document, source.Id);
        var duplicate = new GeometryPoint
        {
            Label = GeometryEngine.NextLabel(_document),
            Kind = GeometryPointKind.Free,
            X = position.X + offsetX,
            Y = position.Y + offsetY,
            Color = FreePointColor,
            Opacity = source.Opacity,
            Size = source.Size,
            ShowLabel = source.ShowLabel,
            IsVisible = true,
            IsLocked = false
        };
        _document.Points.Add(duplicate);
        return duplicate;
    }

    public GeometryItem DuplicateFigure(Guid itemId, double offsetX = 20, double offsetY = 20)
    {
        var source = _document.Geometry.FirstOrDefault(item => item.Id == itemId) ??
            throw new InvalidDataException($"Unknown geometry object '{itemId}'.");
        var map = new Dictionary<Guid, Guid>();
        var added = new List<GeometryPoint>();
        var addedFigures = new List<GeometryItem>();

        Guid ClonePoint(Guid sourceId)
        {
            if (map.TryGetValue(sourceId, out Guid existing)) return existing;
            var original = _document.Points.FirstOrDefault(point => point.Id == sourceId) ??
                throw new InvalidDataException($"Unknown geometry point '{sourceId}'.");
            var clone = original.Copy();
            clone.Id = Guid.NewGuid();
            clone.IsLocked = false;
            clone.Parents = original.Parents.Select(ClonePoint).ToList();
            clone.Label = GeometryEngine.NextLabel(_document);
            if (clone.Kind == GeometryPointKind.Free)
            {
                clone.X += offsetX;
                clone.Y += offsetY;
            }
            _document.Points.Add(clone);
            added.Add(clone);
            map[sourceId] = clone.Id;
            if (clone.Kind != GeometryPointKind.Free)
                SetResolvedPosition(clone);
            return clone.Id;
        }

        try
        {
            var duplicate = source.Copy();
            duplicate.Id = Guid.NewGuid();
            duplicate.Name = NextObjectName(source.Kind);
            duplicate.PointIds = source.PointIds.Select(ClonePoint).ToList();
            duplicate.X1 += offsetX;
            duplicate.Y1 += offsetY;
            duplicate.X2 += offsetX;
            duplicate.Y2 += offsetY;
            duplicate.IsLocked = false;
            duplicate.IsVisible = true;
            duplicate.OwnerId = null;
            _document.Geometry.Add(duplicate);
            addedFigures.Add(duplicate);
            if (duplicate.Kind is GeometryKind.Polygon or GeometryKind.Triangle)
            {
                duplicate.PolygonEdgesInitialized = true;
                for (int index = 0; index < duplicate.PointIds.Count; index++)
                {
                    var edge = AddFigure(GeometryKind.Segment,
                        [duplicate.PointIds[index], duplicate.PointIds[(index + 1) % duplicate.PointIds.Count]]);
                    edge.OwnerId = duplicate.Id;
                    edge.Color = duplicate.Color;
                    edge.FillColor = duplicate.Color;
                    addedFigures.Add(edge);
                }
            }
            return duplicate;
        }
        catch
        {
            foreach (var figure in addedFigures) _document.Geometry.Remove(figure);
            foreach (var point in added) _document.Points.Remove(point);
            throw;
        }
    }

    public string NextObjectName(GeometryKind kind)
    {
        string prefix = kind switch
        {
            GeometryKind.Polygon or GeometryKind.Triangle => "Polygon",
            GeometryKind.Circle => "Circle",
            GeometryKind.Line => "Line",
            GeometryKind.Ray => "Ray",
            GeometryKind.Segment => "Segment",
            GeometryKind.Polyline => "Polyline",
            GeometryKind.Vector => "Vector",
            GeometryKind.Semicircle => "Semicircle",
            GeometryKind.CircularArc => "Arc",
            GeometryKind.CircularSector => "Sector",
            GeometryKind.Angle => "Angle",
            GeometryKind.Measurement => "Measure",
            GeometryKind.Ellipse => "Ellipse",
            GeometryKind.Hyperbola => "Hyperbola",
            GeometryKind.Parabola => "Parabola",
            GeometryKind.Conic => "Conic",
            GeometryKind.Rectangle => "Rectangle",
            _ => "Object"
        };
        var used = _document.Geometry.Select(item => item.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (int index = 1; index < 10000; index++)
        {
            string candidate = $"{prefix} {index}";
            if (!used.Contains(candidate)) return candidate;
        }
        throw new InvalidOperationException("Too many named geometry objects.");
    }

    private void SetResolvedPosition(GeometryPoint point)
    {
        var position = GeometryEngine.Resolve(_document, point.Id);
        point.X = position.X;
        point.Y = position.Y;
    }

    private void EnsurePointsExist(IEnumerable<Guid> ids)
    {
        var known = _document.Points.Select(point => point.Id).ToHashSet();
        foreach (Guid id in ids)
            if (!known.Contains(id))
                throw new InvalidDataException($"Unknown geometry point '{id}'.");
    }

    private void EnsureUniqueLabel(string label)
    {
        if (_document.Points.Any(point => string.Equals(point.Label, label,
                StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException($"Point label '{label}' already exists.");
    }

    private void EnsureUniqueObjectName(string name)
    {
        if (_document.Geometry.Any(item => string.Equals(item.Name, name,
                StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException($"Object name '{name}' already exists.");
    }

    private static double SquaredDistance((double X, double Y) first, (double X, double Y) second)
    {
        double dx = second.X - first.X;
        double dy = second.Y - first.Y;
        return dx * dx + dy * dy;
    }

    private static void EnsureFinite(double value, string name)
    {
        if (!double.IsFinite(value)) throw new ArgumentOutOfRangeException(name);
    }
}
