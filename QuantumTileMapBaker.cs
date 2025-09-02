using System.Collections.Generic;
using Photon.Deterministic;
using Quantum;
using UnityEditor;
using UnityEngine;

[assembly: QuantumMapBakeAssembly]

public class QuantumTileMapBaker : MapDataBakerCallback
{
    public override void OnBeforeBake(QuantumMapData data) { }

    public override void OnBake(QuantumMapData data)
    {
        // Your map
        Map map = data.GetAsset(true);

        // Get tilemap
        GameObject tilemapGo = GameObject.FindGameObjectWithTag("TilemapToBake").gameObject;
        var tilemapCollider = tilemapGo.GetComponent<CompositeCollider2D>();

        // Get shapes from collider
        var physicsShapeGroup = new PhysicsShapeGroup2D();
        int shapes = tilemapCollider.GetShapes(physicsShapeGroup);

        List<PhysicsShape2D> allShapes = new();
        List<Vector2> allVertices = new();

        physicsShapeGroup.GetShapeData(allShapes, allVertices);

        List<MapStaticCollider2D> collidersToAdd = new();
        
        // Loop over all shapes in collider
        foreach (var shape in allShapes)
        {
            // Get vertices in this shape
            Vector2[] shapeVertices = new Vector2[shape.vertexCount];
            allVertices.CopyTo(shape.vertexStartIndex, shapeVertices, 0, shape.vertexCount);
            
            // "shapeVertices" now contains the individual vertices in this polygon
            // Create a MapStaticCollider2D Polygon and add to 

            var collider = new MapStaticCollider2D()
            {
                Position = FPVector2.Zero, // Local tilemap offset is already baked into vertices
                Rotation = FP._0,
                Layer = tilemapCollider.gameObject.layer,
                ShapeType = Shape2DType.Polygon,
                PolygonCollider = new MapStaticCollider2DPolygonData()
                {
                    Vertices = new FPVector2[shapeVertices.Length],
                    Normals = new FPVector2[shapeVertices.Length]
                }
            };
            
            // Convert Unity vertices to Quantum vertices
            for (int i = 0; i < shapeVertices.Length; i++)
            {
                FP x = shapeVertices[i].x.ToFP();
                FP y = shapeVertices[i].y.ToFP();

                // Round to nearest whole number if we are within epsilon
                x = (FPMath.Abs(x - FPMath.Round(x)) < FP.Epsilon ? FPMath.Round(x) : x);
                y = (FPMath.Abs(y - FPMath.Round(y)) < FP.Epsilon ? FPMath.Round(y) : y);

                collider.PolygonCollider.Vertices[i] = new FPVector2(x, y);
            }
            
            // Compute normals (edge normals, counter-clockwise winding)
            for (int i = 0; i < collider.PolygonCollider.Vertices.Length; i++)
            {
                FPVector2 v0 = collider.PolygonCollider.Vertices[i];
                FPVector2 v1 = collider.PolygonCollider.Vertices[(i + 1) % collider.PolygonCollider.Vertices.Length];
                FPVector2 edge = v1 - v0;

                // Outward normal (right-perpendicular if vertices are CCW)
                FPVector2 normal = new FPVector2(edge.Y, -edge.X).Normalized;

                // Round to nearest whole number if within epsilon
                normal.X = (FPMath.Abs(normal.X - FPMath.Round(normal.X)) < FP.Epsilon ? FPMath.Round(normal.X) : normal.X);
                normal.Y = (FPMath.Abs(normal.Y - FPMath.Round(normal.Y)) < FP.Epsilon ? FPMath.Round(normal.Y) : normal.Y);

                collider.PolygonCollider.Normals[i] = normal;
            }


            collidersToAdd.Add(collider);
        }
        
        // Quantum's manually-placed static colliders already exist at this point. We just want to add our new polygons to the array

        // Merge collidersToAdd and currentColliders
        List<MapStaticCollider2D> merged = new();
        merged.AddRange(collidersToAdd);
        if (map.StaticColliders2D != null)
        {
            // The colliders Quantum has already added to the array
            merged.AddRange(map.StaticColliders2D);
        }
        
        Log.Info($"Tilemap static colliders converted and baked into polygons: {collidersToAdd.Count}");
        Log.Info($"Pre-existing static colliders baked by Quantum: {map.StaticColliders2D.Length}");
        
        // Add all colliders to Quantum's baked data
        map.StaticColliders2D = merged.ToArray();
        Log.Info($"Baked a total of {map.StaticColliders2D.Length} colliders.");
        
        // Tell unity that the map changed and needs to be saved (might not be necessary? not sure.)
        EditorUtility.SetDirty(map);
    }
}
