using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Gaslighting
{
    /// <summary>
    /// The draggable key on the main menu. Drop it on the door to unlock it;
    /// dropped anywhere else, it slides back into its box.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class MainMenuKey : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [Tooltip("Where the key has to be dropped (the door).")]
        public RectTransform target;
        [Tooltip("How close (in canvas pixels, 1920x1080 reference) to the door's center counts as a hit.")]
        public float snapRadius = 110f;
        public float returnSpeed = 10f;
        [Tooltip("Key scale while it is being dragged.")]
        public float dragScale = 1.1f;

        public event Action Unlocked;

        RectTransform m_Rect;
        Vector2 m_Home;
        Vector2 m_GrabOffset;
        bool m_Locked;
        Coroutine m_Move;

        public bool IsLocked => m_Locked;

        void Awake()
        {
            m_Rect = (RectTransform)transform;
            m_Home = m_Rect.anchoredPosition;
        }

        public void OnBeginDrag(PointerEventData e)
        {
            if (m_Locked) return;
            if (m_Move != null) StopCoroutine(m_Move);
            m_GrabOffset = m_Rect.anchoredPosition - ToParent(e);
            m_Rect.localScale = Vector3.one * dragScale;
            m_Rect.SetAsLastSibling();
        }

        public void OnDrag(PointerEventData e)
        {
            if (m_Locked) return;
            m_Rect.anchoredPosition = ToParent(e) + m_GrabOffset;
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (m_Locked) return;
            m_Rect.localScale = Vector3.one;

            if (target && Vector2.Distance(m_Rect.anchoredPosition, target.anchoredPosition) <= snapRadius)
            {
                m_Locked = true;
                m_Move = StartCoroutine(MoveTo(target.anchoredPosition, () => Unlocked?.Invoke()));
            }
            else
            {
                m_Move = StartCoroutine(MoveTo(m_Home, null));
            }
        }

        Vector2 ToParent(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                (RectTransform)m_Rect.parent, e.position, e.pressEventCamera, out var local);
            return local;
        }

        IEnumerator MoveTo(Vector2 dest, Action done)
        {
            while ((m_Rect.anchoredPosition - dest).sqrMagnitude > 0.25f)
            {
                m_Rect.anchoredPosition = Vector2.Lerp(m_Rect.anchoredPosition, dest,
                    1f - Mathf.Exp(-returnSpeed * Time.unscaledDeltaTime));
                yield return null;
            }
            m_Rect.anchoredPosition = dest;
            m_Move = null;
            done?.Invoke();
        }
    }
}
