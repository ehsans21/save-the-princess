using System.Collections.Generic;
using UnityEngine;

namespace SaveThePrincess
{
    // ============================================================
    //  ObjectPool<T>  –  generic reusable object pool
    //  Prevents GC pressure on frequently spawned/despawned objects
    //  (fluid particles, splash effects, damage numbers, etc.)
    // ============================================================
    public class ObjectPool<T> where T : Component
    {
        private readonly T              _prefab;
        private readonly Transform      _parent;
        private readonly Stack<T>       _inactive = new Stack<T>();
        private readonly List<T>        _active   = new List<T>();

        /// <summary>How many objects are currently live in the scene.</summary>
        public int ActiveCount => _active.Count;

        // ----------------------------------------------------------
        public ObjectPool(T prefab, Transform parent, int preWarm = 10)
        {
            _prefab = prefab;
            _parent = parent;

            for (int i = 0; i < preWarm; i++)
                _inactive.Push(CreateNew());
        }

        // ----------------------------------------------------------
        /// <summary>Retrieve an object from the pool (or create one if empty).</summary>
        public T Get(Vector3 position, Quaternion rotation)
        {
            T obj = _inactive.Count > 0 ? _inactive.Pop() : CreateNew();
            obj.transform.SetPositionAndRotation(position, rotation);
            obj.gameObject.SetActive(true);
            _active.Add(obj);
            return obj;
        }

        /// <summary>Retrieve an object at the origin.</summary>
        public T Get() => Get(Vector3.zero, Quaternion.identity);

        // ----------------------------------------------------------
        /// <summary>Return an object to the pool.</summary>
        public void Return(T obj)
        {
            if (obj == null) return;
            obj.gameObject.SetActive(false);
            _active.Remove(obj);
            _inactive.Push(obj);
        }

        // ----------------------------------------------------------
        /// <summary>Return ALL active objects to the pool at once.</summary>
        public void ReturnAll()
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                if (_active[i] != null)
                {
                    _active[i].gameObject.SetActive(false);
                    _inactive.Push(_active[i]);
                }
            }
            _active.Clear();
        }

        // ----------------------------------------------------------
        private T CreateNew()
        {
            T obj = Object.Instantiate(_prefab, _parent);
            obj.gameObject.SetActive(false);
            return obj;
        }
    }
}
