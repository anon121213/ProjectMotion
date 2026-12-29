using System;
using UnityEngine;
using UnityEngine.InputSystem;
using VContainer.Unity;

namespace Infrastructure.Input
{
  public interface IInputService
  {
    void Enable();
    void Disable();
    bool IsDisable { get; }
    
    bool IsMoving { get; }
    Vector2 MoveVector { get; }
    event Action<Vector2> OnMove;
    
    event Action OnSprint;
    
    Vector2 Look { get; }
    bool IsLookFromGamepad { get; }
    event Action<Vector2> OnLook;

    bool IsAiming { get; }
  }

  public sealed class InputService : IInputService, IInitializable, IDisposable
  {
    private InputSystem_Actions _input;

    public bool IsDisable { get; private set; }

    public bool IsMoving { get; private set; }
    public Vector2 MoveVector { get; private set; }
    public event Action<Vector2> OnMove;

    public event Action OnSprint;

    public event Action<Vector2> OnLook;
    public Vector2 Look { get; private set; }
    public bool IsLookFromGamepad { get; private set; }
    
    public bool IsAiming => _input.Player.Aim.IsPressed();

    public void Initialize()
    {
      _input = new InputSystem_Actions();
      _input.Player.Move.performed += OnMovePerformed;
      _input.Player.Move.canceled += OnMoveCanceled;
      _input.Player.Sprint.performed += OnSpringPerformed;
      _input.Player.Look.performed += OnLookPerformed;
      _input.Player.Look.canceled += OnLookCanceled;
    }

    private void OnLookPerformed(InputAction.CallbackContext obj)
    {
      Look = obj.ReadValue<Vector2>();
      IsLookFromGamepad = obj.control.device is Gamepad;
      OnLook?.Invoke(Look);
    }

    private void OnLookCanceled(InputAction.CallbackContext obj)
    {
      Look = Vector2.zero;
      OnLook?.Invoke(Look);
    }

    private void OnSpringPerformed(InputAction.CallbackContext obj)
    {
      OnSprint?.Invoke();
    }

    private void OnMoveCanceled(InputAction.CallbackContext obj)
    {
      IsMoving = false;
      MoveVector = Vector2.zero;
      OnMove?.Invoke(Vector2.zero);
    }

    private void OnMovePerformed(InputAction.CallbackContext obj)
    {
      IsMoving = true;
      MoveVector = obj.ReadValue<Vector2>();
      OnMove?.Invoke(MoveVector);
    }

    public void Enable()
    {
      _input.Enable();
      IsDisable = false;
    }

    public void Disable()
    {
      _input.Disable();
      IsDisable = true;
    }
    
    public void Dispose()
    {
      _input.Player.Move.performed -= OnMovePerformed;
      _input.Player.Move.canceled -= OnMoveCanceled;
      _input.Player.Sprint.performed -= OnSpringPerformed;
      _input.Player.Look.performed -= OnLookPerformed;
      _input.Player.Look.canceled -= OnLookCanceled;
      _input?.Dispose();
    }
  }
}