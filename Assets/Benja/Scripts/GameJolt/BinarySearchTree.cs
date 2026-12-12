using System;
using System.Collections.Generic;

public class BinarySearchTree<TKey, TValue>
{
    private class Node
    {
        public TKey Key;
        public TValue Value;
        public Node Left;
        public Node Right;

        public Node(TKey key, TValue value)
        {
            Key = key;
            Value = value;
        }
    }

    private readonly IComparer<TKey> comparer;
    private Node root;

    public int Count { get; private set; }

    public BinarySearchTree(IComparer<TKey> comparer = null)
    {
        this.comparer = comparer ?? Comparer<TKey>.Default;
    }

    public void Insert(TKey key, TValue value)
    {
        root = Insert(root, key, value);
        Count++;
    }

    private Node Insert(Node node, TKey key, TValue value)
    {
        if (node == null) return new Node(key, value);

        if (comparer.Compare(key, node.Key) < 0) node.Left = Insert(node.Left, key, value);
        else node.Right = Insert(node.Right, key, value);

        return node;
    }

    public void Clear()
    {
        root = null;
        Count = 0;
    }

    public void InOrder(Func<TKey, TValue, bool> visit) => InOrder(root, visit);

    private static bool InOrder(Node node, Func<TKey, TValue, bool> visit)
    {
        if (node == null) return true;
        if (!InOrder(node.Left, visit)) return false;
        if (!visit(node.Key, node.Value)) return false;
        return InOrder(node.Right, visit);
    }

    public void ReverseInOrder(Func<TKey, TValue, bool> visit) => ReverseInOrder(root, visit);

    private static bool ReverseInOrder(Node node, Func<TKey, TValue, bool> visit)
    {
        if (node == null) return true;
        if (!ReverseInOrder(node.Right, visit)) return false;
        if (!visit(node.Key, node.Value)) return false;
        return ReverseInOrder(node.Left, visit);
    }

    public List<TValue> Take(int limit, bool descending)
    {
        var result = new List<TValue>();
        if (limit <= 0) return result;

        Func<TKey, TValue, bool> collect = (key, value) =>
        {
            result.Add(value);
            return result.Count < limit;
        };

        if (descending) ReverseInOrder(collect);
        else InOrder(collect);

        return result;
    }

    public bool TryGetMin(out TKey key, out TValue value) => TryGetEdge(true, out key, out value);
    public bool TryGetMax(out TKey key, out TValue value) => TryGetEdge(false, out key, out value);

    private bool TryGetEdge(bool min, out TKey key, out TValue value)
    {
        key = default;
        value = default;
        if (root == null) return false;

        Node node = root;
        while ((min ? node.Left : node.Right) != null) node = min ? node.Left : node.Right;

        key = node.Key;
        value = node.Value;
        return true;
    }

    public int Height => HeightOf(root);

    private static int HeightOf(Node node) => node == null ? 0 : 1 + Math.Max(HeightOf(node.Left), HeightOf(node.Right));
}
