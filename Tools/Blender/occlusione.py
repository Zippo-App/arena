"""Finishing of an arena: faces turned to the outside, then contact shadows computed once and stored in the model.

The scripts that build the scenery mirror the space, so their faces look inside: the sun would light the wrong
side and the ground would always be in the shade. Every piece is turned here to its open side.

Then it splits the large faces near the ground of the scene, so that a corner can be darker than the middle of a wall,
and writes the result in the UVs, which arenas do not use otherwise. The shader Arena/Flat reads:
  uv.x       0 open, 1 completely closed. A model without UVs reads 0 and looks as before
  uv.y       how the point moves, from the attribute Moto. See dettagli.py
The result is a new version of the .blend, to export as usual.

  blender -b ArtSource/Blender/ENV_Elementale_v002.blend -P Tools/Blender/occlusione.py -- ArtSource/Blender/ENV_Elementale_v003.blend
  blender -b ArtSource/Blender/ENV_Elementale_v003.blend -P Tools/Blender/arena_pipeline.py -- export
"""
import math
import os
import sys

import bpy
import bmesh  # after bpy, which provides it
from mathutils import Vector
from mathutils.bvhtree import BVHTree

OUT = os.path.abspath(sys.argv[-1])
REACH = 2.2                       # metres: farther surfaces do not count
SAMPLES = 32
# Longest edge of a face, for each object. Leaves are already small, and the horizon is far away.
LONGEST = {'Pavimento': .8, 'Strutture': 1.2, 'Mura': 1.6}
HIGHEST = 9.0                     # metres: above, nobody looks closely
OPEN = {'Orizzonte'}              # never closed: too far to be seen


def split(obj, longest):
    mesh = bmesh.new()
    mesh.from_mesh(obj.data)
    for _ in range(3):
        edges = [e for e in mesh.edges if e.calc_length() > longest and min(v.co.z for v in e.verts) < HIGHEST]
        if not edges:
            break
        bmesh.ops.subdivide_edges(mesh, edges=edges, cuts=1, use_grid_fill=True)
    # Faces with many corners would be cut into slivers by the exporter.
    bmesh.ops.triangulate(mesh, faces=[f for f in mesh.faces if len(f.verts) > 4])
    mesh.to_mesh(obj.data)
    mesh.free()


def pieces(mesh):
    """Groups of connected faces."""
    seen = set()
    for first in mesh.faces:
        if first in seen:
            continue
        seen.add(first)
        piece, waiting = [], [first]
        while waiting:
            face = waiting.pop()
            piece.append(face)
            for edge in face.edges:
                for other in edge.link_faces:
                    if other not in seen:
                        seen.add(other)
                        waiting.append(other)
        yield piece


def turn_outside(objects):
    """A solid by its volume, a flat drawing or a leaf by the side where there is more room."""
    tree = tree_of(objects)
    for obj in objects:
        mesh = bmesh.new()
        mesh.from_mesh(obj.data)
        turned = []
        for piece in pieces(mesh):
            if all(len(edge.link_faces) == 2 for face in piece for edge in face.edges):
                origin = piece[0].verts[0].co
                out = sum(f.normal.dot(f.calc_center_median() - origin) * f.calc_area() for f in piece)
            else:
                out = 0.0
                for face in piece[:12]:
                    center = face.calc_center_median()
                    room = [tree.ray_cast(center + face.normal * side * .02, face.normal * side, 1.5)[3] or 1.5 for side in (1, -1)]
                    # Lying leaves have the same room on both sides: the lit one is above.
                    out += (room[0] - room[1] + face.normal.z * .2) * face.calc_area()
            if out < 0:
                turned += piece
        bmesh.ops.reverse_faces(mesh, faces=turned)
        print(obj.name, len(turned), 'faces of', len(mesh.faces), 'turned')
        mesh.to_mesh(obj.data)
        mesh.free()


def tree_of(objects):
    points, faces = [], []
    for obj in objects:
        first = len(points)
        points += [v.co.copy() for v in obj.data.vertices]
        faces += [[first + i for i in p.vertices] for p in obj.data.polygons]
    return BVHTree.FromPolygons(points, faces)


def directions():
    """Spread evenly over the half sphere, more of them where the light counts more."""
    golden = math.pi * (3 - math.sqrt(5))
    for index in range(SAMPLES):
        height = math.sqrt(1 - (index + .5) / SAMPLES)
        side = math.sqrt(1 - height * height)
        yield Vector((math.cos(index * golden) * side, math.sin(index * golden) * side, height))


def occlude(objects):
    """Rays from every corner of every face against the whole arena."""
    tree = tree_of(objects)
    around = list(directions())

    for obj in objects:
        mesh = obj.data
        values = [0.0] * (len(mesh.loops) * 2)
        if 'Moto' in mesh.attributes:
            moves = mesh.attributes['Moto'].data
            for loop in mesh.loops:
                values[loop.index * 2 + 1] = moves[loop.vertex_index].value
        for polygon in mesh.polygons:
            if polygon.center.z > HIGHEST or obj.name in OPEN:
                continue
            turn = polygon.normal.to_track_quat('Z', 'Y')
            rays = [turn @ d for d in around]
            for loop in polygon.loop_indices:
                corner = mesh.vertices[mesh.loops[loop].vertex_index].co
                # Not exactly on the edge, where the next face would hide everything.
                start = corner.lerp(polygon.center, .06) + polygon.normal * .015
                closed = 0.0
                for ray in rays:
                    distance = tree.ray_cast(start, ray, REACH)[3]
                    if distance is not None:
                        closed += 1 - distance / REACH
                values[loop * 2] = closed / SAMPLES
        for old in list(mesh.uv_layers):
            mesh.uv_layers.remove(old)
        mesh.uv_layers.new(name='UVMap').data.foreach_set('uv', values)
        print(obj.name, len(mesh.polygons), 'faces, average', round(sum(values[::2]) / len(mesh.loops), 3))


objects = [obj for obj in bpy.context.scene.objects if obj.type == 'MESH']
turn_outside(objects)
for item in objects:
    if item.name in LONGEST:
        split(item, LONGEST[item.name])
occlude(objects)
bpy.ops.wm.save_as_mainfile(filepath=OUT, compress=True)
