// Runs inside the page itself, because only there the calls for passkeys can be caught.
(() => {
  if (window.top !== window || !window.PublicKeyCredential) {
    return;
  }

  const container = CredentialsContainer.prototype;
  const browser = { create: container.create, get: container.get };
  const encode = (buffer) => {
    const bytes = ArrayBuffer.isView(buffer) ? new Uint8Array(buffer.buffer, buffer.byteOffset, buffer.byteLength) : new Uint8Array(buffer);
    return btoa(Array.from(bytes, (byte) => String.fromCharCode(byte)).join("")).replaceAll("+", "-").replaceAll("/", "_").replaceAll("=", "");
  };
  const decode = (text) => Uint8Array.from(atob(text.replaceAll("-", "+").replaceAll("_", "/")), (character) => character.charCodeAt(0)).buffer;
  const list = (credentials) => (credentials ?? []).map(({ id }) => ({ id: encode(id) }));

  const wishes = {
    create: ({ challenge, rp, user, pubKeyCredParams, excludeCredentials }) => ({
      challenge: encode(challenge),
      rp: { id: rp.id, name: rp.name },
      user: { id: encode(user.id), name: user.name, displayName: user.displayName },
      pubKeyCredParams: Array.from(pubKeyCredParams, ({ type, alg }) => ({ type, alg })),
      excludeCredentials: list(excludeCredentials),
    }),
    get: ({ challenge, rpId, allowCredentials }) => ({ challenge: encode(challenge), rpId, allowCredentials: list(allowCredentials) }),
  };

  // A website that asks for a security key gets one, and suggestions inside a field stay with the browser.
  const isForUs = (options) =>
    options?.publicKey
    && !["conditional", "silent"].includes(options.mediation)
    && options.publicKey.authenticatorSelection?.authenticatorAttachment !== "cross-platform";

  function ask(kind, options, signal) {
    return new Promise((resolve, reject) => {
      const id = crypto.randomUUID();
      const receive = ({ source, data }) => {
        if (source === window && data?.hinkelsteinAnswer === id) {
          window.removeEventListener("message", receive);
          resolve(data.answer);
        }
      };
      window.addEventListener("message", receive);
      signal?.addEventListener("abort", () => {
        window.removeEventListener("message", receive);
        reject(signal.reason);
      }, { once: true });
      window.postMessage({ hinkelsteinWish: id, kind, options: JSON.stringify(options) }, location.origin);
    });
  }

  function build(answer) {
    const isNew = Boolean(answer.response.attestationObject);
    const values = { clientDataJSON: decode(answer.response.clientDataJSON) };
    if (isNew) {
      values.attestationObject = decode(answer.response.attestationObject);
      values.getTransports = () => answer.response.transports;
      values.getAuthenticatorData = () => decode(answer.response.authenticatorData);
      values.getPublicKey = () => decode(answer.response.publicKey);
      values.getPublicKeyAlgorithm = () => answer.response.publicKeyAlgorithm;
    } else {
      values.authenticatorData = decode(answer.response.authenticatorData);
      values.signature = decode(answer.response.signature);
      values.userHandle = decode(answer.response.userHandle);
    }

    return shape(PublicKeyCredential, {
      id: answer.id,
      rawId: decode(answer.rawId),
      type: answer.type,
      authenticatorAttachment: answer.authenticatorAttachment,
      response: shape(isNew ? AuthenticatorAttestationResponse : AuthenticatorAssertionResponse, values),
      getClientExtensionResults: () => structuredClone(answer.clientExtensionResults),
      toJSON: () => structuredClone(answer),
    });
  }

  function shape(type, values) {
    const properties = Object.entries(values).map(([name, value]) => [name, { value, enumerable: true }]);
    return Object.create(type.prototype, Object.fromEntries(properties));
  }

  // While Hinkelstein is in front, the browser would refuse to ask for another passkey.
  function untilFocused() {
    return document.hasFocus() ? Promise.resolve() : new Promise((resolve) => window.addEventListener("focus", resolve, { once: true }));
  }

  async function answer(kind, self, options) {
    if (!isForUs(options)) {
      return browser[kind].call(self, options);
    }

    options.signal?.throwIfAborted();
    const { problem, answer: given } = await ask(kind, wishes[kind](options.publicKey), options.signal);
    if (problem === "AlreadyThere") {
      throw new DOMException("There is a passkey for this account already.", "InvalidStateError");
    }

    if (problem || !given) {
      await untilFocused();
      return browser[kind].call(self, options);
    }

    return build(JSON.parse(given));
  }

  for (const kind of ["create", "get"]) {
    const replacement = { [kind](options) { return answer(kind, this, options); } }[kind];
    Object.defineProperty(container, kind, { value: replacement, writable: true, enumerable: true, configurable: true });
  }

  PublicKeyCredential.isUserVerifyingPlatformAuthenticatorAvailable = async () => true;
})();
