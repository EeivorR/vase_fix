using NUnit.Framework;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class playerController : MonoBehaviour
{
    [Header("input settings")]
    public InputActionProperty move;
    public InputActionProperty jump;

    [Header("player settings")]
    public Transform playerBody;
    public Transform cameraTransform;
    public float speed = 5f;
    public float jumpForce = 5f;
    private Rigidbody rb;
    private bool isGrounded;

    [Header("mouse sensitivity Settings")]
    public float sensitivity = 1f; 
    public float yMinLimit = -80f; 
    public float yMaxLimit = 80f;  

    private float xRotation = 0f; 
    private float yRotation = 0f; 

    [Header("rayCast settings")]
    public LayerMask groundLayer;
    public float groundRayLength = 1f;
    public LayerMask rayLayer;
    public float rayLength = 100f;

    [Header("mouse scroll settings")]
    public float minDistance = 1f;
    public float maxDistance = 10f;
    public float scrollSpeed = 1f;
    private float currentDistance;

    [Header("other settings")]
    public float vasePartMinDistance = 0f;
    public float vasePartMaxDistance = 5f;
    public float vasePartEscapeSpeed = 1f;

    private float grapOffset = 0f;
    private bool isGrapping;
    private vasePartical vasePart;
    private yoloLabeler MainCamera;
    private GameObject vase;
    private List<Vector3> vasePartNeighborsRequiredPosition_ = new List<Vector3>();

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        isGrapping = false;
    }

    private void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        MainCamera = Camera.main.GetComponent<yoloLabeler>();
        vase = GameObject.FindGameObjectWithTag("vase");

        for (int i = 0; i < vase.transform.childCount; i++)
        {
            GameObject vp = vase.transform.GetChild(i).gameObject;
            if (vp != null)
            {
               MainCamera.targetTags.Add(vp.tag);
            }
        }

    }

    private void OnEnable()
    {
       move.action.Enable();
    }

    private void OnDisable()
    {
        move.action.Disable();
    }

    /// <summary>
    /// Calculates and sets the player's velocity based on input from the movement action, camera orientation, and speed.
    /// </summary>

    private void getVelocity()
    {
        Vector2 inputVector = move.action.ReadValue<Vector2>();

        Vector3 forward = cameraTransform.forward;
        Vector3 right = cameraTransform.right;

        forward.y = 0f;
        right.y = 0f;
        forward.Normalize();
        right.Normalize();

        Vector3 movement = forward * inputVector.y + right * inputVector.x;

        rb.linearVelocity = movement * speed + new Vector3(0, rb.linearVelocity.y, 0);

    }

    /// <summary>
    /// Checks if the player is grounded by casting a ray downward and returns true if it hits the ground layer within a specified distance.
    /// </summary>

    private bool IsGrounded()
    {
        float extraHeight = 0.1f;
        RaycastHit hit;
        if (Physics.Raycast(transform.position, Vector3.down, out hit, groundRayLength + extraHeight, groundLayer))
        {
            return true;
        }
        return false;
    }

    /// <summary>
    /// Controls the rotation of the camera and player body based on mouse movement, with sensitivity and clamping applied.
    /// </summary>

    private void cameraRotationControl()
    {
        Vector2 mouseDelta = Mouse.current.delta.ReadValue();

        float mouseX = mouseDelta.x * sensitivity * Time.deltaTime;
        float mouseY = mouseDelta.y * sensitivity * Time.deltaTime;

        yRotation -= mouseY;
        yRotation = Mathf.Clamp(yRotation, yMinLimit, yMaxLimit);
        Quaternion targetCameraRotation = Quaternion.Euler(yRotation, 0f, 0f);

        xRotation += mouseX;
        Quaternion targetPlayerRotation = Quaternion.Euler(0f, xRotation, 0f);

        float smoothSpeed = 10f; 
        cameraTransform.localRotation = Quaternion.Lerp(cameraTransform.localRotation, targetCameraRotation, smoothSpeed * Time.deltaTime);
        playerBody.localRotation = Quaternion.Lerp(playerBody.localRotation, targetPlayerRotation, smoothSpeed * Time.deltaTime);
    }

    /// <summary>
    /// Shoots a ray from the camera's position in the forward direction and logs the name of the hit object, if any.
    /// </summary>

    private void ShootRay()
    {
        if (Mouse.current.leftButton.isPressed)
        {
            Camera cam = Camera.main;
            Vector3 origin = cam.transform.position;
            Vector3 direction = cam.transform.forward;

            RaycastHit hit;

            if (Physics.Raycast(origin, direction, out hit, rayLength, rayLayer) && !isGrapping)
            {
                vasePart = hit.collider.GetComponent<vasePartical>();
                Debug.Log("vase part name : "+vasePart.name);
                isGrapping = true;
            }

            if (vasePart != null)
            {
                vasePart.transform.GetComponent<Rigidbody>().isKinematic = true;

                float scroll = Mouse.current.scroll.y.ReadValue();

                currentDistance -= scroll * scrollSpeed * Time.deltaTime;
                currentDistance = Mathf.Clamp(currentDistance, minDistance, maxDistance);

                vasePart.transform.position = origin + direction * currentDistance;

                for (int i = 0; i < vasePart.vasePartNeighbors.Count; i++)
                {
                    vasePart.vasePartNeighbors[i].GetComponent<Rigidbody>().isKinematic = true;

                    vasePart.vasePartNeighbors[i].transform.position = vasePart.vasePartNeighborsRequiredPosition[i].transform.position;
                    vasePart.vasePartNeighbors[i].transform.rotation = vasePart.vasePartNeighborsRequiredPosition[i].transform.rotation;

                    vasePartNeighborsRequiredPosition_.Add(vasePart.vasePartNeighborsRequiredPosition[i].transform.localPosition);
                }


                if (Mouse.current.rightButton.isPressed)
                {
                    grapOffset += vasePartEscapeSpeed * Time.deltaTime;

                    for (int i = 0; i < vasePart.vasePartNeighbors.Count; i++)
                    {
                        Vector3 direction_ = (vasePart.vasePartNeighbors[i].transform.position - vasePart.transform.position).normalized;
                        vasePart.vasePartNeighborsRequiredPosition[i].transform.position += direction_ * grapOffset;
                    }
                }

                if (Mouse.current.middleButton.isPressed)
                {
                    grapOffset += vasePartEscapeSpeed * Time.deltaTime;

                    for (int i = 0; i < vasePart.vasePartNeighbors.Count; i++)
                    {
                        Vector3 direction_ = (vasePart.transform.position - vasePart.vasePartNeighbors[i].transform.position).normalized;
                        vasePart.vasePartNeighborsRequiredPosition[i].transform.position += direction_ * grapOffset;
                    }
                }

            }
        }
        else if (Mouse.current.leftButton.wasReleasedThisFrame)
        {
            if (vasePart != null)
            {
                vasePart.transform.GetComponent<Rigidbody>().isKinematic = false;

                for (int i = 0; i < vasePart.vasePartNeighbors.Count; i++)
                {
                    vasePart.vasePartNeighborsRequiredPosition[i].transform.localPosition = vasePartNeighborsRequiredPosition_[i];
                    vasePart.vasePartNeighbors[i].GetComponent<Rigidbody>().isKinematic = false;   
                }

                vasePartNeighborsRequiredPosition_.Clear();
                vasePart = null;
                isGrapping = false;
                currentDistance = 1f;
                grapOffset = 0f;
            }
        }

    }

    private void FixedUpdate()
    {
        isGrounded = IsGrounded();
        if (isGrounded && jump.action.ReadValue<float>() > 0.1f)
        {
            rb.AddForce(Vector3.up * jumpForce, ForceMode.Impulse);
        }
        getVelocity();
        cameraRotationControl();
    }

    private void Update()
    {
        ShootRay();
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawRay(transform.position, Vector3.down * groundRayLength);

        if (Camera.main != null)
        {
            Vector3 origin = Camera.main.transform.position;
            Vector3 direction = Camera.main.transform.forward * rayLength;
            Gizmos.color = Color.blue;
            Gizmos.DrawRay(origin, direction);
        }
    }

}
