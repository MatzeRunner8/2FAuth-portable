<?php

namespace App\Http\Controllers\Auth;

use App\Facades\Settings;
use App\Http\Controllers\Auth\Traits\HasAuthenticatedPayload;
use App\Http\Controllers\Controller;
use App\Http\Requests\UserStoreRequest;
use App\Models\User;
use Illuminate\Auth\Events\Registered;
use Illuminate\Foundation\Auth\RegistersUsers;
use Illuminate\Http\JsonResponse;
use Illuminate\Http\Response;
use Illuminate\Support\Facades\Hash;
use Illuminate\Support\Facades\Log;

class RegisterController extends Controller
{
    /*
    |--------------------------------------------------------------------------
    | Register Controller
    |--------------------------------------------------------------------------
    |
    | This controller handles the registration of new users as well as their
    | validation and creation. By default this controller uses a trait to
    | provide this functionality without requiring any additional code.
    |
    */

    use HasAuthenticatedPayload, RegistersUsers;

    /**
     * Handle a registration request for the application.
     *
     * @return JsonResponse
     */
    public function register(UserStoreRequest $request)
    {
        if (Settings::get('disableRegistration') == true) {
            return response()->json(['message' => 'forbidden'], Response::HTTP_FORBIDDEN);
        }

        $validated = $request->validated();

        event(new Registered($user = $this->create($validated)));

        $this->guard()->login($user);
        /**
         * @var User|null
         */
        $user = $this->guard()->user();

        return response()->json($this->authenticatedPayload('account created', $user), 201);
    }

    /**
     * Create a new user instance after a valid registration.
     *
     * @return User
     */
    protected function create(array $data)
    {
        $user = User::create([
            'name'     => $data['name'],
            'email'    => $data['email'],
            'password' => Hash::make($data['password']),
        ]);

        Log::info(sprintf('User ID #%s created', $user->id));

        if (User::count() == 1) {
            $user->promoteToAdministrator();
            $user->save();
            Log::notice(sprintf('User ID #%s set as administrator', $user->id));

            // jb: portable single-person build - close the registration after the first (admin)
            // account and keep the secrets encrypted in the database from the start.
            if (config('2fauth.config.isPortableApp')) {
                Settings::set('disableRegistration', true);
                Settings::set('useEncryption', true);
                Log::notice('Portable mode: registration closed, database encryption enabled');
            }
        }

        return $user;
    }
}
