using Labor4_1;
using Silk.NET.Maths;
using Silk.NET.OpenGL;
using System.Globalization;

namespace Labor4_1
{
    internal class ObjResourceReader
    {
        /// <summary>
        /// One triangle of the model. The indices are zero based.
        /// NormalIndices is null if the file gives no normals for the face.
        /// </summary>
        private record ObjFace(int[] VertexIndices, int[]? NormalIndices);

        public static unsafe GlObject CreateObjectWithColor(GL Gl, string resourceName, float[] faceColor)
        {
            uint vao = Gl.GenVertexArray();
            Gl.BindVertexArray(vao);

            List<float[]> objVertices;
            List<float[]> objNormals;
            List<ObjFace> objFaces;

            ReadObjData(resourceName, out objVertices, out objNormals, out objFaces);

            List<float> glVertices = new List<float>();
            List<float> glColors = new List<float>();
            List<uint> glIndices = new List<uint>();

            CreateGlArraysFromObjArrays(faceColor, objVertices, objNormals, objFaces, glVertices, glColors, glIndices);

            return CreateOpenGlObject(Gl, vao, glVertices, glColors, glIndices);
        }

        private static unsafe GlObject CreateOpenGlObject(GL Gl, uint vao, List<float> glVertices, List<float> glColors, List<uint> glIndices)
        {
            uint offsetPos = 0;
            uint offsetNormal = offsetPos + (3 * sizeof(float));
            uint vertexSize = offsetNormal + (3 * sizeof(float));

            uint vertices = Gl.GenBuffer();
            Gl.BindBuffer(GLEnum.ArrayBuffer, vertices);
            Gl.BufferData(GLEnum.ArrayBuffer, (ReadOnlySpan<float>)glVertices.ToArray().AsSpan(), GLEnum.StaticDraw);
            Gl.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, vertexSize, (void*)offsetPos);
            Gl.EnableVertexAttribArray(0);

            Gl.EnableVertexAttribArray(2);
            Gl.VertexAttribPointer(2, 3, VertexAttribPointerType.Float, false, vertexSize, (void*)offsetNormal);

            uint colors = Gl.GenBuffer();
            Gl.BindBuffer(GLEnum.ArrayBuffer, colors);
            Gl.BufferData(GLEnum.ArrayBuffer, (ReadOnlySpan<float>)glColors.ToArray().AsSpan(), GLEnum.StaticDraw);
            Gl.VertexAttribPointer(1, 4, VertexAttribPointerType.Float, false, 0, null);
            Gl.EnableVertexAttribArray(1);

            uint indices = Gl.GenBuffer();
            Gl.BindBuffer(GLEnum.ElementArrayBuffer, indices);
            Gl.BufferData(GLEnum.ElementArrayBuffer, (ReadOnlySpan<uint>)glIndices.ToArray().AsSpan(), GLEnum.StaticDraw);

            // release array buffer
            Gl.BindBuffer(GLEnum.ArrayBuffer, 0);
            uint indexArrayLength = (uint)glIndices.Count;

            return new GlObject(vao, vertices, colors, indices, indexArrayLength, Gl);
        }

        private static unsafe void CreateGlArraysFromObjArrays(float[] faceColor, List<float[]> objVertices, List<float[]> objNormals, List<ObjFace> objFaces, List<float> glVertices, List<float> glColors, List<uint> glIndices)
        {
            Dictionary<string, int> glVertexIndices = new Dictionary<string, int>();

            foreach (var objFace in objFaces)
            {
                var aObjVertex = objVertices[objFace.VertexIndices[0]];
                var a = new Vector3D<float>(aObjVertex[0], aObjVertex[1], aObjVertex[2]);
                var bObjVertex = objVertices[objFace.VertexIndices[1]];
                var b = new Vector3D<float>(bObjVertex[0], bObjVertex[1], bObjVertex[2]);
                var cObjVertex = objVertices[objFace.VertexIndices[2]];
                var c = new Vector3D<float>(cObjVertex[0], cObjVertex[1], cObjVertex[2]);

                // only used if the file does not provide normals for this face
                var faceNormal = Vector3D.Normalize(Vector3D.Cross(b - a, c - a));

                // process 3 vertices
                for (int i = 0; i < objFace.VertexIndices.Length; ++i)
                {
                    var objVertex = objVertices[objFace.VertexIndices[i]];

                    var normal = faceNormal;
                    if (objFace.NormalIndices != null)
                    {
                        var objNormal = objNormals[objFace.NormalIndices[i]];
                        normal = Vector3D.Normalize(new Vector3D<float>(objNormal[0], objNormal[1], objNormal[2]));
                    }

                    // create gl description of vertex
                    List<float> glVertex = new List<float>();
                    glVertex.AddRange(objVertex);
                    glVertex.Add(normal.X);
                    glVertex.Add(normal.Y);
                    glVertex.Add(normal.Z);
                    // add textrure, color

                    // check if vertex exists
                    var glVertexStringKey = string.Join(" ", glVertex);
                    if (!glVertexIndices.ContainsKey(glVertexStringKey))
                    {
                        glVertices.AddRange(glVertex);
                        glColors.AddRange(faceColor);
                        glVertexIndices.Add(glVertexStringKey, glVertexIndices.Count);
                    }

                    // add vertex to triangle indices
                    glIndices.Add((uint)glVertexIndices[glVertexStringKey]);
                }
            }
        }

        private static void ReadObjData(string resourceName, out List<float[]> objVertices, out List<float[]> objNormals, out List<ObjFace> objFaces)
        {
            objVertices = new List<float[]>();
            objNormals = new List<float[]>();
            objFaces = new List<ObjFace>();

            var assembly = typeof(ObjResourceReader).Assembly;
            var names = assembly.GetManifestResourceNames();
            var fullResourceName = names.FirstOrDefault(n => n.EndsWith(resourceName, StringComparison.OrdinalIgnoreCase))
                ?? throw new FileNotFoundException(
                    $"Nincs beagyazva: {resourceName}. Beagyazott fajlok: [{string.Join(", ", names)}]");

            using (Stream objStream = assembly.GetManifestResourceStream(fullResourceName)!)
            using (StreamReader objReader = new StreamReader(objStream))
            {
                while (!objReader.EndOfStream)
                {
                    var line = objReader.ReadLine();

                    if (String.IsNullOrWhiteSpace(line) || line.Trim().StartsWith("#"))
                        continue;

                    // fields can be separated by any number of spaces or tabs
                    var parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                    var lineClassifier = parts[0];
                    var lineData = parts.Skip(1).ToArray();

                    switch (lineClassifier)
                    {
                        case "v":
                            objVertices.Add(ParseVector(lineData));
                            break;
                        case "vn":
                            objNormals.Add(ParseVector(lineData));
                            break;
                        case "f":
                            AddFace(lineData, objVertices.Count, objNormals.Count, objFaces);
                            break;
                    }
                }
            }
        }

        private static float[] ParseVector(string[] lineData)
        {
            float[] vector = new float[3];
            for (int i = 0; i < vector.Length; ++i)
                vector[i] = float.Parse(lineData[i], CultureInfo.InvariantCulture);
            return vector;
        }

        /// <summary>
        /// Processes a face line. A corner can be given as v, v/vt, v//vn or v/vt/vn.
        /// Polygons with more than 3 corners are split into a triangle fan.
        /// </summary>
        private static void AddFace(string[] lineData, int vertexCount, int normalCount, List<ObjFace> objFaces)
        {
            var vertexIndices = new int[lineData.Length];
            var normalIndices = new int[lineData.Length];
            bool hasNormals = true;

            for (int i = 0; i < lineData.Length; ++i)
            {
                var corner = lineData[i].Split('/');
                vertexIndices[i] = ParseIndex(corner[0], vertexCount);

                if (corner.Length > 2 && corner[2].Length > 0)
                    normalIndices[i] = ParseIndex(corner[2], normalCount);
                else
                    hasNormals = false;
            }

            for (int i = 1; i < lineData.Length - 1; ++i)
            {
                objFaces.Add(new ObjFace(
                    [vertexIndices[0], vertexIndices[i], vertexIndices[i + 1]],
                    hasNormals ? [normalIndices[0], normalIndices[i], normalIndices[i + 1]] : null));
            }
        }

        /// <summary>
        /// OBJ indices start at 1. Negative values count backwards from the last element read so far.
        /// </summary>
        private static int ParseIndex(string text, int count)
        {
            int index = int.Parse(text, CultureInfo.InvariantCulture);
            return index > 0 ? index - 1 : count + index;
        }
    }
}